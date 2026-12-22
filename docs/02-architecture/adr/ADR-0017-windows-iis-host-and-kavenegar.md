# ADR-0017: Production on One Windows/IIS Server, SMS through Kavenegar

- Status: Accepted
- Date: 2026-12-22
- Amends: [ADR-0010](ADR-0010-custom-domain-tls-via-reverse-proxy.md) (its fallback applies; automatic certificates stay open under Q-06) and [ADR-0013](ADR-0013-sms-notifications-and-otp.md) (settles the provider).

## Context
On 2026-12-22 the product owner answered Q-05 and Q-10: production runs on their own Windows server, the one that is already the test host, and the SMS provider is Kavenegar.

## Decision
1. **IIS hosts both apps directly** (ASP.NET Core Module), one site and one application pool each, with SQL Server on the same server. There is no separate reverse proxy, so `TrustedProxies` stays empty unless something is put in front later.
2. **Test and production share the server but nothing else:** own IIS sites, application pools, databases, media folders, settings files and `IpHashSalt`. A deployment to the test sites never touches production.
3. **Certificates are installed per host name in IIS** by the operator (fallback of ADR-0010). Automating that is Q-06 and F-DOM-05.
4. **Workers need a process that never sleeps:** the CMS pool runs with `AlwaysRunning` and no idle timeout, because the outbox and the payment reconciliation run in it.
5. **SMS goes through one adapter for Kavenegar** behind `ISmsSender`. Its API key is in the settings file on the server only. Messages use templates that are registered in the Kavenegar panel; their texts are in [SHOP.md](../../04-modules/SHOP.md) §10.

## Consequences
- (+) One known environment, already reached by the deployment workflow.
- (−) A fault of the server takes test and production down together, and a load on one is felt by the other. A backup on the same server is not a backup: the copy elsewhere (DEPLOYMENT §6) is required before launch.
- (−) A new SMS text needs an approved template before it can be sent.
