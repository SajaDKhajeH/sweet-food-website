# ADR-0030: Favourites of Visitors

- Status: Accepted
- Date: 2026-12-28

## Context
Visitors of a shop keep products they like ([FAVORITES-PRODUCT-PLAN.md](../../07-project-management/FAVORITES-PRODUCT-PLAN.md)). It has to work without signing in, also in a shop without buyers' accounts. Home page, lists and products come from the page cache, which gives the same page to everybody ([ADR-0014](ADR-0014-cross-app-cache-invalidation.md)); until now only the number of lines in the cart was part of its key. A heart that is full for one visitor and empty for the next does not fit into that.

## Decision
1. **Two places, one list.** Who is signed in has rows (`BuyerFavorite`), a guest has a cookie with the ids of the products and nothing else. The cookie is a wish that the database confirms, as with the cart.
2. **The cookie of the guest is sent to `/favorites` only** (`Path`), so 100 ids do not travel with each page and image. Everything that reads or changes the list is therefore below that address.
3. **The first request below `/favorites` after signing in moves the cookie into the account.** The sign-in itself knows nothing about favourites and cannot fail because of them.
4. **Kept pages are the same for everybody.** They have empty hearts; a script fills them with the answer of `/favorites?handler=State`. The favourites are not part of the key of the page cache.
5. **A second cookie holds only the number** and can be read by scripts. Without it the script asks nothing, so visitors without favourites cost no request. It decides nothing.

## Consequences
- (+) The page cache keeps its hit rate; nothing of a visitor can get into a kept page.
- (+) Works in a catalogue, and before the migration has run for everybody who is not signed in.
- (−) One small request more for each page with products, for visitors who have favourites.
- (−) Hearts fill a moment after the page. Without scripts they stay empty in lists; adding twice changes nothing.
- (−) The list of a guest ends with the cookie: 180 days, or when the browser is cleaned.

## Rejected
- **Rows for guests too**, under a random id: every visitor and crawler that presses a heart leaves rows somebody has to clean up.
- **`localStorage`:** the server could not show the page or move the list to the account without a script.
- **The list in the key of the page cache:** nearly every visitor would get a page of their own.
