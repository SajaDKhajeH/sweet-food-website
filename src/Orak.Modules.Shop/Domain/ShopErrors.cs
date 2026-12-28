using Orak.SharedKernel.Results;

namespace Orak.Modules.Shop.Domain;

internal static class ShopErrors
{
    /// <summary>Key in the details of a validation error: the property that caused it.</summary>
    internal const string Field = "field";

    public static readonly Error NameRequired = new Error("shop.catalog.name_required", "Shop.Catalog.NameRequired");

    public static readonly Error TextTooLong = new Error("shop.catalog.text_too_long", "Shop.Catalog.TextTooLong");

    public static readonly Error SlugInvalid = new Error("shop.catalog.slug_invalid", "Shop.Catalog.SlugInvalid");

    public static readonly Error SlugTaken = new Error("shop.catalog.slug_taken", "Shop.Catalog.SlugTaken");

    public static readonly Error StatusInvalid = new Error("shop.catalog.status_invalid", "Shop.Catalog.StatusInvalid");

    public static readonly Error ImageNotFound = new Error("shop.catalog.image_not_found", "Shop.Catalog.ImageNotFound");

    public static readonly Error CategoryNotFound = new Error("shop.category.not_found", "Shop.Category.NotFound");

    public static readonly Error CategoryHasProducts =
        new Error("shop.category.has_products", "Shop.Category.HasProducts");

    public static readonly Error PageNotFound = new Error("shop.page.not_found", "Shop.Page.NotFound");

    public static readonly Error PageEmpty = new Error("shop.page.empty", "Shop.Page.Empty");

    /// <summary>A starter page whose text nobody has written yet.</summary>
    public static readonly Error PageHasPlaceholder =
        new Error("shop.page.has_placeholder", "Shop.Page.HasPlaceholder");

    public static readonly Error ProductNotFound = new Error("shop.product.not_found", "Shop.Product.NotFound");

    /// <summary>Somebody else saved the product since it was opened.</summary>
    public static readonly Error ProductConflict = new Error("shop.product.conflict", "Shop.Product.Conflict");

    public static readonly Error CategoryRequired =
        new Error("shop.product.category_required", "Shop.Product.CategoryRequired");

    public static readonly Error UnitInvalid = new Error("shop.product.unit_invalid", "Shop.Product.UnitInvalid");

    public static readonly Error PriceInvalid = new Error("shop.product.price_invalid", "Shop.Product.PriceInvalid");

    public static readonly Error QuantityInvalid =
        new Error("shop.product.quantity_invalid", "Shop.Product.QuantityInvalid");

    public static readonly Error QuantityNotWhole =
        new Error("shop.product.quantity_not_whole", "Shop.Product.QuantityNotWhole");

    public static readonly Error WidthInvalid = new Error("shop.product.width_invalid", "Shop.Product.WidthInvalid");

    public static readonly Error SortOrderInvalid =
        new Error("shop.product.sort_order_invalid", "Shop.Product.SortOrderInvalid");

    public static readonly Error VariantRequired =
        new Error("shop.product.variant_required", "Shop.Product.VariantRequired");

    public static readonly Error TooManyVariants =
        new Error("shop.product.too_many_variants", "Shop.Product.TooManyVariants");

    public static readonly Error ColorNameRequired =
        new Error("shop.product.color_name_required", "Shop.Product.ColorNameRequired");

    public static readonly Error ColorNameRepeated =
        new Error("shop.product.color_name_repeated", "Shop.Product.ColorNameRepeated");

    public static readonly Error ColorInvalid = new Error("shop.product.color_invalid", "Shop.Product.ColorInvalid");

    public static readonly Error StockInvalid = new Error("shop.product.stock_invalid", "Shop.Product.StockInvalid");

    /// <summary>The same for what is sold by the piece.</summary>
    public static readonly Error PiecesInvalid = new Error("shop.product.stock_invalid", "Shop.Product.PiecesInvalid");

    public static readonly Error PriceChangeInvalid =
        new Error("shop.price_change.value_invalid", "Shop.PriceChange.ValueInvalid");

    public static readonly Error PriceChangeOutOfRange =
        new Error("shop.price_change.out_of_range", "Shop.PriceChange.OutOfRange");

    public static readonly Error PriceChangeConflict = new Error("shop.price_change.conflict", "Shop.PriceChange.Conflict");

    public static readonly Error LowStockInvalid =
        new Error("shop.product.low_stock_invalid", "Shop.Product.LowStockInvalid");

    /// <summary>More was taken away than sales have left meanwhile.</summary>
    public static readonly Error StockTooLow = new Error("shop.product.stock_too_low", "Shop.Product.StockTooLow");

    public static readonly Error TooManyImages =
        new Error("shop.product.too_many_images", "Shop.Product.TooManyImages");

    /// <summary>A published page that a shop with online ordering must keep.</summary>
    public static readonly Error PageNeeded =
        new Error("shop.page.needed", "Shop.Page.Needed");

    public static readonly Error ShippingNotFound =
        new Error("shop.shipping.not_found", "Shop.Shipping.NotFound");

    public static readonly Error ShippingPriceInvalid =
        new Error("shop.shipping.price_invalid", "Shop.Shipping.PriceInvalid");

    public static readonly Error FreeShippingInvalid =
        new Error("shop.shipping.free_from_invalid", "Shop.Shipping.FreeFromInvalid");

    /// <summary>The only active shipping method of a shop with online ordering.</summary>
    public static readonly Error ShippingNeeded =
        new Error("shop.shipping.needed", "Shop.Shipping.Needed");

    /// <summary>Somebody else saved the settings since they were opened.</summary>
    public static readonly Error SettingsConflict =
        new Error("shop.settings.conflict", "Shop.Settings.Conflict");

    /// <summary>The shop sells no fabric.</summary>
    public static readonly Error GuideNotFound = new Error("shop.guide.not_found", "Shop.Guide.NotFound");

    /// <summary>Of the guide of lengths, as the two below.</summary>
    public static readonly Error GuideLengthInvalid =
        new Error("shop.guide.length_invalid", "Shop.Guide.LengthInvalid");

    public static readonly Error GuideWideTakesMore =
        new Error("shop.guide.wide_takes_more", "Shop.Guide.WideTakesMore");

    public static readonly Error GuidePercentInvalid =
        new Error("shop.guide.percent_invalid", "Shop.Guide.PercentInvalid");

    /// <summary>Also where the shop sells no clothing.</summary>
    public static readonly Error SewingNotFound = new Error("shop.sewing.not_found", "Shop.Sewing.NotFound");

    /// <summary>The order was shipped or cancelled, or the garment was given back.</summary>
    public static readonly Error SewingClosed = new Error("shop.sewing.closed", "Shop.Sewing.Closed");

    /// <summary>Somebody else recorded, changed or took back a stage meanwhile.</summary>
    public static readonly Error SewingConflict = new Error("shop.sewing.conflict", "Shop.Sewing.Conflict");

    public static readonly Error SewingStageRequired =
        new Error("shop.sewing.stage_required", "Shop.Sewing.StageRequired");

    public static readonly Error SewingPhotoGone = new Error("shop.sewing.photo_gone", "Shop.Sewing.PhotoGone");

    public static readonly Error TooManySewingPhotos =
        new Error("shop.sewing.too_many_photos", "Shop.Sewing.TooManyPhotos");

    /// <summary>Nothing that arrived, or a shop without reviews.</summary>
    public static readonly Error ReviewNotFound = new Error("shop.review.not_found", "Shop.Review.NotFound");

    public static readonly Error ReviewRatingRequired =
        new Error("shop.review.rating_required", "Shop.Review.RatingRequired");

    /// <summary>The same number reviewed the product with another order.</summary>
    public static readonly Error ReviewExists = new Error("shop.review.exists", "Shop.Review.Exists");

    public static readonly Error ReviewFormExpired = new Error("shop.review.expired", "Shop.Review.Expired");

    /// <summary>The buyer changed or deleted it, or a colleague decided, after it was looked at.</summary>
    public static readonly Error ReviewConflict = new Error("shop.review.conflict", "Shop.Review.Conflict");

    public static readonly Error ReviewReasonRequired =
        new Error("shop.review.reason_required", "Shop.Review.ReasonRequired");

    /// <summary>Also where the shop sells no clothing.</summary>
    public static readonly Error SizeChartNotFound = new Error("shop.size_chart.not_found", "Shop.SizeChart.NotFound");

    public static readonly Error SizeChartNameTaken =
        new Error("shop.size_chart.name_taken", "Shop.SizeChart.NameTaken");

    public static readonly Error SizeChartUsed = new Error("shop.size_chart.used", "Shop.SizeChart.Used");

    public static readonly Error SizeChartEmpty = new Error("shop.size_chart.empty", "Shop.SizeChart.Empty");

    public static readonly Error SizeChartKindRequired =
        new Error("shop.size_chart.kind_required", "Shop.SizeChart.KindRequired");

    public static readonly Error SizeNameInvalid = new Error("shop.size.name_invalid", "Shop.Size.NameInvalid");

    public static readonly Error SizeNameRepeated = new Error("shop.size.name_repeated", "Shop.Size.NameRepeated");

    /// <summary>In centimetres, of a person or a garment.</summary>
    public static readonly Error MeasureInvalid = new Error("shop.size.measure_invalid", "Shop.Size.MeasureInvalid");

    /// <summary>Sewing to measure without a measure to ask for.</summary>
    public static readonly Error AskedMeasuresRequired =
        new Error("shop.garment.asked_measures_required", "Shop.Garment.AskedMeasuresRequired");

    public static readonly Error SewingExtraInvalid =
        new Error("shop.garment.sewing_extra_invalid", "Shop.Garment.SewingExtraInvalid");

    public static readonly Error DepositPercentInvalid =
        new Error("shop.settings.deposit_percent_invalid", "Shop.Settings.DepositPercentInvalid");

    /// <summary>The buyer still owes a part of the price.</summary>
    public static readonly Error RestUnpaid =
        new Error("shop.order.rest_unpaid", "Shop.Order.RestUnpaid");

    /// <summary>It was paid or changed since the page was read.</summary>
    public static readonly Error RestChanged =
        new Error("shop.order.rest_changed", "Shop.Order.RestChanged");

    public static readonly Error RestAskedJustNow =
        new Error("shop.order.rest_asked_just_now", "Shop.Order.RestAskedJustNow");

    public static readonly Error RefundAmountInvalid =
        new Error("shop.order.refund_amount_invalid", "Shop.Order.RefundAmountInvalid");

    public static readonly Error PreparationDaysInvalid =
        new Error("shop.garment.preparation_days_invalid", "Shop.Garment.PreparationDaysInvalid");

    public static readonly Error ModelHeightInvalid =
        new Error("shop.garment.model_height_invalid", "Shop.Garment.ModelHeightInvalid");

    public static readonly Error GarmentChoiceInvalid =
        new Error("shop.garment.choice_invalid", "Shop.Garment.ChoiceInvalid");

    public static readonly Error TooManySizes = new Error("shop.garment.too_many_sizes", "Shop.Garment.TooManySizes");

    public static readonly Error TooManyMatches =
        new Error("shop.garment.too_many_matches", "Shop.Garment.TooManyMatches");

    public static readonly Error MerchantCodeInvalid =
        new Error("shop.settings.merchant_code_invalid", "Shop.Settings.MerchantCodeInvalid");

    public static readonly Error InstallmentCodeInvalid =
        new Error("shop.settings.installment_code_invalid", "Shop.Settings.InstallmentCodeInvalid");

    /// <summary>Offering it needs the codes, and a server that has its gateway.</summary>
    public static readonly Error InstallmentNeedsCodes =
        new Error("shop.settings.installment_needs_codes", "Shop.Settings.InstallmentNeedsCodes");

    public static readonly Error TrustBadgeInvalid =
        new Error("shop.settings.trust_badge_invalid", "Shop.Settings.TrustBadgeInvalid");

    public static readonly Error DomainProofInvalid =
        new Error("shop.settings.domain_proof_invalid", "Shop.Settings.DomainProofInvalid");

    /// <summary>The server has no gateway (<c>Payments:Provider</c>).</summary>
    public static readonly Error OrderingUnavailable =
        new Error("shop.settings.ordering_unavailable", "Shop.Settings.OrderingUnavailable");

    public static readonly Error OrderingNeedsGateway =
        new Error("shop.settings.ordering_needs_gateway", "Shop.Settings.OrderingNeedsGateway");

    public static readonly Error OrderingNeedsShipping =
        new Error("shop.settings.ordering_needs_shipping", "Shop.Settings.OrderingNeedsShipping");

    public static readonly Error OrderingNeedsPages =
        new Error("shop.settings.ordering_needs_pages", "Shop.Settings.OrderingNeedsPages");

    /// <summary>Archive it instead.</summary>
    public static readonly Error ProductOrdered =
        new Error("shop.product.ordered", "Shop.Product.Ordered");

    /// <summary>Make it inactive instead.</summary>
    public static readonly Error VariantOrdered =
        new Error("shop.product.variant_ordered", "Shop.Product.VariantOrdered");

    public static readonly Error CheckoutFieldRequired =
        new Error("shop.checkout.field_required", "Shop.Checkout.FieldRequired");

    public static readonly Error TooManyUnpaidOrders =
        new Error("shop.checkout.too_many_unpaid", "Shop.Checkout.TooManyUnpaid");

    public static readonly Error StockAlertChoiceRequired =
        new Error("shop.stock_alert.choice_required", "Shop.StockAlert.ChoiceRequired");

    public static readonly Error StockAlertExpired = new Error("shop.stock_alert.form_expired", "Shop.StockAlert.FormExpired");

    public static readonly Error TooManyStockAlerts = new Error("shop.stock_alert.too_many", "Shop.StockAlert.TooMany");

    public static readonly Error CheckoutMobileInvalid =
        new Error("shop.checkout.mobile_invalid", "Shop.Checkout.MobileInvalid");

    public static readonly Error CheckoutPostalCodeInvalid =
        new Error("shop.checkout.postal_code_invalid", "Shop.Checkout.PostalCodeInvalid");

    public static readonly Error CheckoutShippingRequired =
        new Error("shop.checkout.shipping_required", "Shop.Checkout.ShippingRequired");

    public static readonly Error CheckoutTermsRequired =
        new Error("shop.checkout.terms_required", "Shop.Checkout.TermsRequired");

    public static readonly Error OrderNotFound =
        new Error("shop.order.not_found", "Shop.Order.NotFound");

    public static readonly Error OrderConflict =
        new Error("shop.order.conflict", "Shop.Order.Conflict");

    public static readonly Error TrackingCodeInvalid =
        new Error("shop.order.tracking_code_invalid", "Shop.Order.TrackingCodeInvalid");

    public static readonly Error RefundReferenceInvalid =
        new Error("shop.order.refund_reference_invalid", "Shop.Order.RefundReferenceInvalid");

    /// <summary>It was sent, or tried too often.</summary>
    public static readonly Error MessageNotRetried =
        new Error("shop.order.message_not_retried", "Shop.Order.MessageNotRetried");

    public static readonly Error NoteRequired =
        new Error("shop.order.note_required", "Shop.Order.NoteRequired");

    public static readonly Error CancelReasonRequired =
        new Error("shop.order.cancel_reason_required", "Shop.Order.CancelReasonRequired");

    /// <summary>The gateway was asked again and still does not say whether the buyer paid.</summary>
    public static readonly Error PaymentStillUnclear =
        new Error("shop.payment.still_unclear", "Shop.Payment.StillUnclear");

    /// <summary>More than is left of what was sold or paid.</summary>
    public static readonly Error ReturnQuantityInvalid =
        new Error("shop.return.quantity_invalid", "Shop.Return.QuantityInvalid");

    public static readonly Error ReturnAmountInvalid =
        new Error("shop.return.amount_invalid", "Shop.Return.AmountInvalid");

    /// <summary>All of it together is more than the buyer paid.</summary>
    public static readonly Error ReturnTooMuch =
        new Error("shop.return.too_much", "Shop.Return.TooMuch");

    public static readonly Error ReturnEmpty =
        new Error("shop.return.empty", "Shop.Return.Empty");

    public static readonly Error ReturnReasonRequired =
        new Error("shop.return.reason_required", "Shop.Return.ReasonRequired");

    public static readonly Error OrderEmpty =
        new Error("shop.order.empty", "Shop.Order.Empty");

    /// <summary>Somebody bought it meanwhile, or it is not sold any more.</summary>
    public static readonly Error OrderStockGone =
        new Error("shop.order.stock_gone", "Shop.Order.StockGone");

    public static readonly Error PaymentMethodRequired =
        new Error("shop.order.payment_method_required", "Shop.Order.PaymentMethodRequired");

    /// <summary>The number, the address or the shop has had enough codes for now.</summary>
    public static readonly Error LoginTooOften =
        new Error("shop.login.too_often", "Shop.Login.TooOften");

    public static readonly Error LoginNotSent =
        new Error("shop.login.not_sent", "Shop.Login.NotSent");

    public static readonly Error LoginCodeInvalid =
        new Error("shop.login.code_invalid", "Shop.Login.CodeInvalid");

    /// <summary>The sign-in has to be started again.</summary>
    public static readonly Error LoginOver =
        new Error("shop.login.over", "Shop.Login.Over");

    public static readonly Error DiscountNotFound =
        new Error("shop.discount.not_found", "Shop.Discount.NotFound");

    /// <summary>It can be ended instead.</summary>
    public static readonly Error DiscountUsed =
        new Error("shop.discount.used", "Shop.Discount.Used");

    public static readonly Error DiscountPercentInvalid =
        new Error("shop.discount.percent_invalid", "Shop.Discount.PercentInvalid");

    public static readonly Error DiscountAmountInvalid =
        new Error("shop.discount.amount_invalid", "Shop.Discount.AmountInvalid");

    public static readonly Error DiscountTiersInvalid =
        new Error("shop.discount.tiers_invalid", "Shop.Discount.TiersInvalid");

    public static readonly Error DiscountTargetsRequired =
        new Error("shop.discount.targets_required", "Shop.Discount.TargetsRequired");

    public static readonly Error DiscountTimeInvalid =
        new Error("shop.discount.time_invalid", "Shop.Discount.TimeInvalid");

    public static readonly Error DiscountEndsBeforeStart =
        new Error("shop.discount.ends_before_start", "Shop.Discount.EndsBeforeStart");

    public static readonly Error DiscountCodeInvalid =
        new Error("shop.discount.code_invalid", "Shop.Discount.CodeInvalid");

    public static readonly Error DiscountCodeTaken =
        new Error("shop.discount.code_taken", "Shop.Discount.CodeTaken");

    public static readonly Error DiscountLimitInvalid =
        new Error("shop.discount.limit_invalid", "Shop.Discount.LimitInvalid");

    public static readonly Error AddressNotFound =
        new Error("shop.address.not_found", "Shop.Address.NotFound");

    public static readonly Error TooManyAddresses =
        new Error("shop.address.too_many", "Shop.Address.TooMany");

    /// <summary>Visitors cannot see the product any more.</summary>
    public static readonly Error FavoriteNotFound =
        new Error("shop.favorite.not_found", "Shop.Favorite.NotFound");

    public static readonly Error TooManyFavorites =
        new Error("shop.favorite.too_many", "Shop.Favorite.TooMany");

    /// <summary>This server takes real money (<see cref="Services.LoginCodeDelivery"/>).</summary>
    public static readonly Error LoginCodeStaysHidden =
        new Error("shop.settings.login_code_stays_hidden", "Shop.Settings.LoginCodeStaysHidden");

    internal static Error For(this Error error, string field) =>
        error with { Details = new Dictionary<string, string> { [Field] = field } };
}
