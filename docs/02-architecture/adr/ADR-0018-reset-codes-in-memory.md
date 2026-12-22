# ADR-0018: Password Reset Codes Are Random and Kept in Memory

- Status: Accepted
- Date: 2026-12-22
- Amends: [ADR-0013](ADR-0013-sms-notifications-and-otp.md) (how the code of a password reset is made and sent; everything else there stands).

## Context
ADR-0013 has the code made by the TOTP phone token provider of ASP.NET Core Identity. Its time step is fixed at 3 minutes and it accepts the neighbouring steps, so a code works for several minutes and not for the 2 we promise. The same code comes back when another is asked for within a step, it can be used more than once, and it does not count attempts, so the count needs a place of its own anyway. ADR-0013 also has the message sent within the request: the time that takes would tell which numbers have an account.

## Decision
1. A code is a random 6-digit number. Each reset lives in the memory of the CMS process, under a random 256-bit id that the form carries: the number, a keyed hash of the code, its end, the attempts left. No new table.
2. A number without an account gets such a reset as well. No code can pass it.
3. The account is looked up and the message is sent apart from the request, still not through the outbox. A failed delivery is logged and not shown.
4. The limits per number and per client address are counted in the same place.

## Consequences
- (+) Exactly 2 minutes, 5 attempts per code, one use; a new code ends the old one; nothing about a code is on disk.
- (−) A restart of the CMS ends the open resets: the user asks for a new code. It also forgets the counts.
- (−) With more than one CMS process this state has to move to a shared store. The other limits have the same condition.
