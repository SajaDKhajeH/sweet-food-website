#!/usr/bin/env bash
# Uploads one published app to its folder on an IIS host: upload-ftp.sh <publish-dir> <remote-dir>
# Environment: FTP_SERVER (host or host:port), FTP_USERNAME, FTP_PASSWORD,
#              FTP_TLS = verify (default) | no-verify | off, OFFLINE_WAIT = seconds (default 15).
# It never deletes anything on the host except the app_offline files it puts there, so the settings file, logs and
# media survive, and a wrong folder name cannot wipe another site.
set -euo pipefail

source_dir=${1:?publish directory}
remote_dir=${2:?remote directory}
here=$(cd "$(dirname "$0")" && pwd)
: "${FTP_SERVER:?}" "${FTP_USERNAME:?}" "${FTP_PASSWORD:?}"

case "${FTP_TLS:-verify}" in
  verify) force=true allow=true verify=true ;;
  no-verify) force=true allow=true verify=false ;;
  off) force=false allow=false verify=false ;;
  *) echo "::error::FTP_TLS must be verify, no-verify or off."; exit 2 ;;
esac

# Quotes a value for an lftp command line.
q() {
  local value=${1//\\/\\\\}
  printf '"%s"' "${value//\"/\\\"}"
}

server=${FTP_SERVER#*://}
server=${server%%/*}

# The commands go through standard input and the password through the environment, so neither is in the process list.
run_lftp() {
  {
    cat <<EOF
set cmd:fail-exit true
${LFTP_DEBUG:+debug $LFTP_DEBUG}
set net:timeout 30
set net:max-retries 4
set net:reconnect-interval-base 5
set ftp:ssl-allow $allow
set ftp:ssl-force $force
set ftp:ssl-protect-data true
set ssl:verify-certificate $verify
open --env-password -u $(q "$FTP_USERNAME") $(q "ftp://$server")
cd $(q "$remote_dir")
EOF
    cat
  } | LFTP_PASSWORD=$FTP_PASSWORD lftp
}

# IIS stops the app while app_offline.htm exists; until then its DLLs are locked. It reads the file the moment it
# appears, so the file arrives under another name. The rename is refused if a failed run left one: that is overwritten.
echo "Taking the app offline"
if ! run_lftp <<EOF
put $(q "$here/app_offline.htm") -o app_offline.new
mv app_offline.new app_offline.htm || put $(q "$here/app_offline.htm")
rm -f app_offline.new
EOF
then
  # Only the TLS offer and refusals: the rest of the dialogue has no place in a public log.
  echo "What the server answered:"
  { LFTP_DEBUG=4 run_lftp 2>&1 <<< "" || true; } | grep -E '^<--- +(AUTH|[45][0-9][0-9])' || echo "(it neither offered TLS nor refused anything)"
  exit 1
fi
sleep "${OFFLINE_WAIT:-15}"

# mirror_app [extra mirror options]. libSkiaSharp.pdb is 100 MB of symbols that the app does not need.
mirror_app() {
  run_lftp <<EOF
mirror --reverse --no-perms --parallel=4 $* --exclude-glob appsettings.*.json --exclude-glob libSkiaSharp.pdb $(q "$source_dir") .
EOF
}

# lftp can report success for a file that arrived cut short, so the sizes on the host are compared after every pass.
# A pass that failed is repeated in full; after one that only left wrong sizes, those files alone are sent again.
options=
complete=false
for attempt in 1 2 3 4 5; do
  echo "Uploading, pass $attempt"
  # shellcheck disable=SC2086 # empty means no option
  if mirror_app $options; then
    options=--ignore-time
    if different=$(mirror_app --ignore-time --dry-run) && [ -z "$different" ]; then
      complete=true
      break
    fi
    echo "Files still missing or incomplete: $(grep -c . <<< "$different" || true)"
  else
    sleep "${OFFLINE_WAIT:-15}"
  fi
done

if [ "$complete" != true ]; then
  echo "::error::The upload is incomplete. The app stays offline (app_offline.htm) until a run succeeds."
  exit 1
fi

run_lftp <<EOF
rm app_offline.htm
EOF
echo "The app is back online"
