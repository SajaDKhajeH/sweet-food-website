# ADR-0019: Buyers Sign In on the Site of the Shop with a Code

- Status: Accepted
- Date: 2026-12-23
- Supersedes: [ADR-0015](ADR-0015-shop-vertical-and-online-payment.md) point 5 ("no buyer accounts"). Buying as a guest stays.
- Amends: [ADR-0004](ADR-0004-separate-cms-and-public-hosts.md) ("no login UI" on the public app), [ADR-0013](ADR-0013-sms-notifications-and-otp.md) (one more SMS with a code).

## Context
Buyers type their name and address for every order, and find an order again only by its link. On 2026-12-23 the product owner asked for sign-in by mobile number and SMS code, a list of orders and saved addresses, and for a setting that shows the code on the page instead of sending it, for demonstrations.

## Decision
1. **A buyer is not a user.** `Buyer`, `BuyerSession` and `BuyerAddress` belong to the Shop module and to one tenant. ASP.NET Core Identity, its cookies and its roles stay in the CMS; a buyer has no permission of any kind. The same number in two shops is two buyers.
2. **No password and no sign-up form.** The first right code makes the account, so every number gets the same answer.
3. **The code** is random, 6 digits, 2 minutes, 5 attempts, and lives in the memory of the public app, as in [ADR-0018](ADR-0018-reset-codes-in-memory.md); the shared parts are `OneTimeCode` and `SendCounter` in SharedKernel. An open sign-in is found by a random 256-bit id in a cookie and only in the shop that started it. The SMS is sent within the request, never through the outbox, which would store the code; so the public app needs the settings of the SMS provider too.
4. **The session** is a random 256-bit token in a cookie; the table holds its SHA-256. It lasts 90 days from the sign-in, whatever the use, and signing out deletes the row. The cookies are `HttpOnly`, `SameSite=Lax` and, over HTTPS, `Secure` with the prefix `__Host-`.
5. **"My orders"** are the orders made while signed in and those with the verified number as recipient: that number gets the SMS with their links anyway.
6. **Showing the code** is a switch of the shop owner that works only where no real money can be paid: not in Production, and only with the fake gateway or the sandbox of the real one. The rule is checked when the setting is saved and again whenever a code is made, so a switch that was left on does nothing on the real site.
7. **Pages** that show something of a buyer are `no-store` and never in the page cache. The header has the same link for everybody.

## Consequences
- (+) A second order needs no typing, and the way back to an order needs no link.
- (+) The strict separation of the CMS stays: a hole in the public app opens no panel.
- (−) The public app now has sessions, so cross-site requests matter there: every form checks `Origin`.
- (−) Whoever holds the SIM card holds the account. A number that the carrier gives to someone else shows the old orders to them.
- (−) A restart of the public app ends the sign-ins that wait for a code and forgets the limits; more than one process needs a shared store.
- (−) Every sign-in costs an SMS. The limits are in [SECURITY.md](../SECURITY.md) §6.

## Rejected
- **ASP.NET Core Identity for buyers:** its user names are unique for the whole platform, and buyers would share tables and cookies with the staff.
- **Sign-in as a condition for buying:** it costs orders.
- **A password for buyers:** one more secret to forget, and the SMS would be needed for the reset.
