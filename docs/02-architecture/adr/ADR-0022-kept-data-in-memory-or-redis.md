# ADR-0022: Kept Data of the Pages, in Memory or in Redis

- Status: Accepted
- Date: 2026-12-24
- Amends: [ADR-0014](ADR-0014-cross-app-cache-invalidation.md) (rejected Redis as extra infrastructure; it is now possible, still not needed).

## Context
The page cache (F-PUB-04) answers most visits, but not searches, filtered lists, a product with a typed quantity, the cart, the checkout, the account and the images. Each of these read the same things again: profile of the site, menu, text pages, filters, discounts, the address of a file. On 2026-12-23 the product owner asked for a memory cache on the server wherever it helps, made so that Redis can take over easily once it is there.

## Decision
1. **One small interface, `ITenantCache` (SharedKernel):** `GetOrReadAsync(name, read)`. It takes the tenant from `ITenantContext`, never from the caller. Without a tenant it only reads.
2. **Only the public app keeps anything.** The CMS and the commands get `NoTenantCache`, which reads each time: whoever changes something sees it at once.
3. **`HybridCache` of .NET below it.** Without a setting it is the memory of the process. With `Cache:Redis` the same values also go to Redis as JSON, and a server that has just started finds them there. Nothing in the code changes.
4. **Out of date is recognized, not removed.** Each value carries the moment before its reading. It counts only if the tenant has no change since then, by the same news as the page cache (`CacheInvalidations`, ADR-0014), with one second for clocks that differ. So it does not matter which server wrote a value to Redis, or how late. Without news for 15 seconds everything is read from the database.
5. **Never for what counts:** the price somebody pays, stock, limits of codes, whether orders are taken, sign-in, permissions, orders and anything of one buyer are read from the database each time. Kept is only what every visitor of the site may see.
6. **A cache that fails costs time, not the page.** Redis has 1 second to connect and 500 ms to answer; after that, or with a value that cannot be read, the database answers.
7. **The key starts with a hash of the build,** so that a new release never reads values of an older one.

## Consequences
- (+) Measured with 3,000 products: a search needs 3 queries instead of 13 and 19 ms instead of 66, the cart 5 ms instead of 15; an image needs no query.
- (+) Switching to Redis is one setting, and taking it out again too.
- (−) What is kept must go through JSON and back. The test with a real Redis compares every kind of page, made from Redis and from the database.
- (−) Redis alone does not make several public servers possible. The page cache, `DomainCache`, the rate limits and the codes of sign-in and reset ([ADR-0018](ADR-0018-reset-codes-in-memory.md), [ADR-0019](ADR-0019-buyer-sign-in.md)) stay in the memory of one process, so A-11 holds.
- (−) Whoever can write to Redis can change what the sites show. It has to listen on the server itself only, or with a password.

## Rejected
- **`IDistributedCache` everywhere:** a trip over the network for each value, also with one server, and every caller writes its own JSON.
- **Tags of `HybridCache` for the removal:** a removal reaches the memory of other servers only when they ask Redis again, and a slow reading could write the old value after it.
- **Keeping results of searches:** there is no end to them.
- **A cache in the CMS:** it changes the data, and has few users at once.
