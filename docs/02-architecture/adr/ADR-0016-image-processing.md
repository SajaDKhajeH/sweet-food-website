# ADR-0016: Image Processing with SkiaSharp, During the Upload

- Status: Accepted
- Date: 2026-12-22
- Amends: [ADR-0009](ADR-0009-media-storage-behind-abstraction.md) (completes its open point on the image library and settles when variants are made; everything else there stays in force).

## Context
ADR-0009 recommends SkiaSharp and asks to verify its license before use. It says that variants are generated on upload; [DEPLOYMENT.md](../../06-development/DEPLOYMENT.md) planned a background worker with a queue and a startup sweep over all tenants for that.

## Decision
1. **Library: SkiaSharp 4.159.0**, with `SkiaSharp.NativeAssets.Linux.NoDependencies` so that a Linux host needs no fontconfig or other system package. Checked on 2026-12-22 on nuget.org: the packages are published by Microsoft under the **MIT** license, without revenue conditions. The native library contains Skia (BSD-3-Clause) and the codecs it uses, also under permissive licenses. Only `Orak.Modules.Media` references it.
2. **Variants are made during the upload**, not by a worker. The user waits a few seconds with the progress in view and the image can be used at once. That needs no queue, no sweep and no query across tenants. At most two images are processed at a time, because one of the greatest size takes 256 MB while open, and twice that when it has to be turned.
3. **The asset row is written before the first file**, with the status `Processing`, and becomes `Ready` with the last one. An interrupted upload stays `Processing`: it is never shown, and the cleanup of F-MED-06 finds its files through it. There is no status `Failed`.
4. **The type is decided by content**: the signature, then a full decode. The file name and the browser's content type are ignored. A cut-off image is refused, and so is one of more than 64 million pixels. The cap counts pixels, not sides, because 48 and 50 megapixel phones make photos a little over 8000 pixels wide.
5. **Only pixels are carried over.** Every stored file is encoded anew, in sRGB and with the EXIF orientation applied. Metadata and anything placed in or after the image are left behind. A file with data after the image is accepted, not refused, because phones append such data to ordinary photos; the data is not stored.
6. **Sizes:** `thumb` 320, `md` 800, `lg` 1600 pixels wide, each in WebP and in the format of the upload, and `original` in the format of the upload only. A WebP upload has WebP only. A smaller image gets every size without being enlarged, so readers need no special case. Of an animated image the first frame is kept.

## Consequences
- (+) Fewer moving parts, and no new place that may read across tenants.
- (−) An upload keeps the CPU of the CMS busy for a few seconds. If that is felt, a worker can take over step 2 without changing the data model.
- (−) A PNG photo makes large PNG fallbacks; they count towards the storage quota.
- Native binaries are part of the release: updates of SkiaSharp are security updates and go with the vulnerability scan.
