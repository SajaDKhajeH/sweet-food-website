# ADR-0027: Private Images

- Status: Accepted
- Date: 2026-12-25
- Amends: [ADR-0009](ADR-0009-media-storage-behind-abstraction.md) (every image of a tenant is public and part of its library).

## Context
A shop for clothing shows a buyer photos of the garment that is being sewn for them ([SHOP.md](../../04-modules/SHOP.md) §12.7). At a fitting such a photo may show the buyer. Until now every image had a public address under `/media`, could be kept by any cache for a year, and was offered in the library for use on the site.

## Decision
1. **A private image is a `MediaAsset` with `IsPrivate`.** It goes through the same upload: same checks, same new encoding without metadata, same sizes, same quota. The mark is given at the upload and never changes.
2. **The media module never shows it by itself.** The library, the readers of the site and `/media/…` leave private images out; to them it does not exist. An owner reads it through `IPrivateImages`, and only after it has decided who may see it.
3. **The address belongs to the owner, not to the image.** The buyer's is below the address of the order, `/order/{accessToken}/photo/{id}/{variant}`, and answers only for a photo of that very order. The staff's is a page of the panel, behind the sign-in and the permission.
4. **Nothing keeps it**: `Cache-Control: private, no-cache` with an ETag, `noindex`, `no-referrer`, same origin only. Every request asks the database, so a photo that is taken away is gone at once.
5. **Nobody can forget one.** What no owner takes is deleted after a day; what is taken off its owner is deleted by the next run of the cleanup. Nobody would see an orphan in the library.

## Consequences
- (+) One upload, one storage, one backup, one quota.
- (+) The next private image (a design a buyer sends, for example) needs an owner and an address, not a new storage.
- (−) Each photo costs a query on each view. An order page has a few, and a browser that has one gets 304.
- (−) Whoever has the link of the order sees the photos, as with the address and the measures.
- (−) Every new reader of `MediaAssets` has to go through `Shown` or say why not.

## Rejected
- **A long random address under `/media`:** caches keep it for a year, and an address that got out can never be closed.
- **Signed addresses that expire:** a page that stays open loses its pictures, and the link of the order is a key already.
- **A table and storage of its own:** the checks of an upload would exist twice, and one of the two would be forgotten.
