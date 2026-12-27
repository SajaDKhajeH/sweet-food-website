# ADR-0028: Paying in Instalments Beside the Card (SnappPay, Digipay)

- Status: Accepted
- Date: 2026-12-27
- Amends: [ADR-0015](ADR-0015-shop-vertical-and-online-payment.md) (one gateway for each server, one code for each shop).

## Context
The product owner asked for SnappPay and Digipay for the fabric shop. Both lend to the buyer and pay the shop. They differ from the card gateway: they want to know who buys what, they come back with a form of another site, they are asked with something the buyer brings back, and Digipay pays the shop only after it has heard that the goods arrived. Until now a server had one gateway and the shop one code.

There was no contract and no test account when this was written, and the official manuals could not be opened. The two adapters follow published clients of other people. **Neither has talked to the real company.**

## Decision
1. **The buyer chooses, at each try.** `OnlinePaymentMethod` is `Card`, `SnappPay` or `Digipay`, asked for at the checkout and on the page of the order. It is not a property of the order: whoever is refused credit pays the same order by card. With one method nothing is asked.
2. **The card stays required** for online ordering. The others come on top, each with four codes and a switch of its own in the shop settings, off by default.
3. **One gateway for each method**, held by `PaymentGateways`. `Payments:Provider` decides for all of them: `Zarinpal` means the real ones, `Fake` three pages of ours, `None` none. No new setting is needed on a server.
4. **Our own name for each try** goes to the lender and is the `GatewayReference`. It is the last part of the return address, `/checkout/return/{reference}`, so nothing depends on how they name their fields.
5. **What the buyer brings back is stored but proves nothing.** `OrderPayment.GatewayReturn` is only what the question needs. For SnappPay the token that only we know decides, for Digipay the answer has to name our reference and our amount.
6. **No return, no question.** Both give the money back by themselves when nobody confirms the payment, so without a return it counts as not paid. A refusal after a return is `Unknown`, never "not paid".
7. **The delivery is reported by the worker** when an order that Digipay lent for becomes `Delivered`, and again every hour until it is accepted.
8. **Money goes back in the panel of the lender.** The CMS says so next to the amount and the owner notes it, as with the card. A transfer to the card of the buyer would leave them with the instalments.

## Consequences
- (+) An order, its stock, the reconciliation and the reports work as before; the report of the payments shows each method by itself.
- (−) SnappPay and Digipay get the mobile number of the buyer and the names of the goods. The buyer reads this beside the choice.
- (−) `/checkout/return` accepts a form from any site. It changes nothing but the stored return of a payment that is not made yet.
- (−) A shop whose staff never presses "delivered" does not get its money from Digipay.

## Rejected
- **A payment page of our own that lists the methods:** one more step for every buyer, also where there is only the card.
- **Instalments without a card gateway:** many buyers have no credit there, and the shop would refuse them after the whole form.
- **Cancelling and refunding by their API now:** it moves real money, and nothing of it could be tried without an account.
- **Asking whether a buyer has credit before showing the choice:** it sends the visits of everybody to the lender.
