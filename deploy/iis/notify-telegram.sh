#!/usr/bin/env bash
# Tells a Telegram chat how a deployment of the stage branch ended. Runs in the repository, with its whole history.
# Environment: TELEGRAM_BOT_TOKEN, TELEGRAM_CHAT_ID, optionally TELEGRAM_MESSAGE_THREAD_ID (a topic of a group);
#              STATUS (success | failure | cancelled), STEPS (the steps context as JSON), AUTHOR, GH_TOKEN,
#              FTP_PUBLIC_DIR, FTP_CMS_DIR, and what GitHub sets itself (GITHUB_*).
# It never fails: a lost message is only a warning.
set -uo pipefail

if [ -z "${TELEGRAM_BOT_TOKEN:-}" ] || [ -z "${TELEGRAM_CHAT_ID:-}" ]; then
  echo "::warning::The secret TELEGRAM_BOT_TOKEN or TELEGRAM_CHAT_ID is not set; no message was sent."
  exit 0
fi

escape() { sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g'; }

repository_url="$GITHUB_SERVER_URL/$GITHUB_REPOSITORY"
branch=$(escape <<< "$GITHUB_REF_NAME")

case "$STATUS" in
  success) result="✅"; outcome="succeeded" ;;
  cancelled) result="⚠️"; outcome="was cancelled" ;;
  *) result="❌"; outcome="failed" ;;
esac

text="🏗 <a href=\"$repository_url\">${GITHUB_REPOSITORY#*/}</a>
🎉 New commit on branch $branch

$result Pipeline <a href=\"$repository_url/actions/runs/$GITHUB_RUN_ID\">$GITHUB_RUN_ID</a> $outcome on branch $branch"

# The ids of the steps are written so that they read as names.
failed=$(jq -r 'to_entries[] | select(.value.outcome == "failure") | .key' <<< "${STEPS:-{\}}" | tr '-' ' ' | escape)
if [ -n "$failed" ]; then text+="
🔎 Failed step: $failed"; fi

text+="
👨🏻‍💻 Committed <a href=\"$repository_url/commit/$GITHUB_SHA\">${GITHUB_SHA:0:7}</a> by $(escape <<< "$AUTHOR")"

# Since the last deployment that succeeded, so that nothing is lost when one fails.
last=$(gh api "repos/$GITHUB_REPOSITORY/actions/workflows/deploy-stage.yml/runs?branch=$GITHUB_REF_NAME&status=success&per_page=1" \
  --jq '.workflow_runs[0].head_sha // empty') || last=
if [ -n "$last" ] && git merge-base --is-ancestor "$last" "$GITHUB_SHA" 2> /dev/null; then
  range=("$last..$GITHUB_SHA")
else
  last=
  range=(-1 "$GITHUB_SHA")
fi

if [ "$STATUS" = success ] && [ -n "$last" ]; then
  migrations=$(git diff --name-only --diff-filter=A "$last" "$GITHUB_SHA" -- src/Orak.Persistence/Migrations |
    sed -nE '/\.Designer\.cs$/d; s|.*/[0-9]{14}_(.+)\.cs$|\1|p' | paste -sd ',' | sed 's/,/, /g' | escape)
  if [ -n "$migrations" ]; then text+="

⚠️ Migration لازم است: $migrations"; fi
fi

# One message holds 4096 characters.
titles=$(git log --no-merges --format='- %<(150,trunc)%s' "${range[@]}" | sed 's/ *$//')
if [ -n "$titles" ]; then
  count=$(wc -l <<< "$titles")
  text+="

✍ Commits ($count):
$(head -n 20 <<< "$titles" | escape)"
  if [ "$count" -gt 20 ]; then text+="
… and $((count - 20)) more"; fi
fi

# On the host the folder of a site is named after its address.
links=
if [[ "${FTP_PUBLIC_DIR:-}" == *.* ]]; then links+="
🛍 <a href=\"https://$(basename "$FTP_PUBLIC_DIR")\">فروشگاه</a>"; fi
if [[ "${FTP_CMS_DIR:-}" == *.* ]]; then links+="
🛠 <a href=\"https://$(basename "$FTP_CMS_DIR")\">پنل</a>"; fi
if [ -n "$links" ]; then text+="
$links"; fi

topic=()
if [ -n "${TELEGRAM_MESSAGE_THREAD_ID:-}" ]; then topic=(--form-string "message_thread_id=$TELEGRAM_MESSAGE_THREAD_ID"); fi

# The address holds the token, so it goes through standard input.
answer=$(printf 'url = "%s/bot%s/sendMessage"\n' "${TELEGRAM_API:-https://api.telegram.org}" "$TELEGRAM_BOT_TOKEN" |
  curl --config - --silent --show-error --fail-with-body --max-time 20 --retry 3 \
    --form-string "chat_id=$TELEGRAM_CHAT_ID" --form-string "text=$text" --form-string "parse_mode=HTML" \
    --form-string 'link_preview_options={"is_disabled":true}' "${topic[@]}") ||
  echo "::warning::Telegram refused the message: $answer"
exit 0
