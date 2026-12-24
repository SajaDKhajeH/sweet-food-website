# ADR-0023: Studio Vertical and Films by Private Link

- Status: Accepted
- Date: 2026-12-24
- Amends: [ADR-0008](ADR-0008-requests-as-form-submissions.md) (requests as `FormSubmission`), for this vertical only.

## Context
On 2026-12-24 the product owner ordered a website for a photography and film studio. Beside the usual pages it was promised that a visitor asks for samples on the site, that the studio chooses films and sends a private link with an end, that every film shows the number of the person who asked, and that requests are registered, followed up, referred to a person and handed to the studio's automation system. The generic forms module and the block pages are not built.

## Decision
1. **A vertical of its own, `Studio`,** with the module `Orak.Modules.Studio` and the schema `studio`. Nothing of the shop is used or changed; a studio has no cart, no payment and no calculated price (ADR-0008 stays valid for prices).
2. **`StudioRequest` instead of `FormSubmission`.** A request leads to links, is assigned, has a follow-up day and an outcome, and is handed to another system. Those are columns with rules, not the free JSON of a form. If the forms module is built, the plain contact form belongs there; this entity stays.
3. **A link is a door with a second lock.** `/v/{token}` (128 bits) shows only that a link exists; the films open with a code sent to the mobile number of the request. The number on the film is therefore one that was proven, not one that was typed.
4. **The number is laid over the player, not burnt into the file.** Burning it in needs one encoding per customer, which the server cannot carry. The page moves three marks over the film and stops the film when they are taken away. It is a deterrent: somebody with enough skill can still get the pieces of the film, and nobody can stop a phone that films the screen. The studio is told so in the help.
5. **Two sources for a film.** A file on our server, or the player of a video service (Negavid) in a frame. Everything else (links, codes, end, counting) is the same for both, so the service can be changed later. Only named hosts may be in a frame, and only on the pages that have such a film.
6. **Every piece of a private film asks the link again.** A link that ended or was revoked stops in the middle of a film. The ticket is a signed cookie, bound to tenant and link, that ends with the link.
7. **The automation system is told, never asked.** Our panel is the source; a request is sent once with an id that never changes and tried again for about a day and a half. Without an address on the server nothing is sent and nothing is shown.
8. **Booking is not rebuilt.** The product owner has a booking product; the site has a button to it.

## Consequences
- (+) The site works completely without any service from outside except SMS.
- (−) Films use the disk and the line of the server: 20 GB per studio by default. For many visitors a video service is the better source.
- (−) The server does not convert films: only MP4 with H.264 is accepted, because every browser plays it.
- (−) With a player of a service, the mark in its own full screen is that of the service and not ours.

## Rejected
- **A link without a code:** whoever gets the message forwarded sees the films under the number of somebody else.
- **DRM of our own:** needs licences and an encoding server, and does not stop a second phone either.
- **HLS with encrypted pieces:** the key goes to the browser all the same; more work for the server, no real gain over 6.
