using System.Globalization;
using System.Text.Json.Nodes;
using Orak.Modules.Content.Services;
using Orak.Modules.Media.Services;
using Orak.Modules.Shop.Domain;
using Orak.Modules.Shop.Services;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Time;
using Orak.Web.Common;

namespace Orak.Web.Public;

/// <summary>
/// What pages tell search engines in the words of schema.org (SEO-PWA.md §1.3): only what the tenant entered, nothing
/// made up. Written into a page by <see cref="SafeHtml.JsonLd"/>.
/// </summary>
/// <param name="origin">Of the site, for absolute addresses.</param>
internal sealed class StructuredData(string origin)
{
    private const int RialPerToman = 10;

    // The UN/CEFACT code.
    private const string Metre = "MTR";

    public JsonObject Store(SiteProfile site) => Business("Store", "store", site);

    public JsonObject Studio(SiteProfile site) => Business("ProfessionalService", "studio", site);

    /// <param name="questions">As they stand on the page, each with its answer.</param>
    public JsonObject Questions(IEnumerable<QuestionAnswer> questions) => Page("FAQPage", new()
    {
        ["mainEntity"] = new JsonArray(
        [
            .. questions.Select(q => Node("Question", new()
            {
                ["name"] = q.Question,
                ["acceptedAnswer"] = Node("Answer", new() { ["text"] = q.Answer }),
            })),
        ]),
    });

    private JsonObject Business(string type, string anchor, SiteProfile site) => Page(type, new()
    {
        ["@id"] = $"{origin}/#{anchor}",
        ["name"] = site.BusinessName,
        ["url"] = $"{origin}/",
        ["description"] = site.DefaultSeoDescription ?? site.Tagline,
        ["logo"] = site.Logo is { } logo ? Address(logo) : null,
        ["image"] = site.Logo is { } image ? Address(image) : null,
        ["telephone"] = International(site.Phone ?? site.Mobile),
        ["email"] = site.Email,
        ["address"] = site.Address is null ? null : Node("PostalAddress", new()
        {
            ["streetAddress"] = site.Address,
            ["addressCountry"] = "IR",
        }),
        ["sameAs"] = Array((site.SocialLinks ?? []).Where(l => l.Network != SocialNetwork.WhatsApp).Select(l => l.Url)),
    });

    /// <summary>The price is that of the page, in Rial, because the Toman has no currency code.</summary>
    /// <param name="product">On the page.</param>
    /// <param name="reviews">The published ones of it.</param>
    /// <param name="latest">Those that stand on the page: nothing is told that visitors do not see.</param>
    public JsonObject Product(ShopProductDetails product, ReviewSummary reviews, IReadOnlyList<ShownReview> latest)
    {
        return Page("Product", new()
        {
            ["name"] = product.Name,
            ["url"] = origin + ShopAddress.Product(product.Slug),
            ["description"] = product.ShortDescription ?? product.SeoDescription,
            ["category"] = product.CategoryName,
            ["material"] = product.Composition,
            ["size"] = Array(product.Variants.Select(v => v.SizeName).OfType<string>().Where(s => s != SizeNames.MadeToMeasure).Distinct()),
            ["image"] = Array(product.Images.Select(Address)),
            ["offers"] = Node("Offer", new()
            {
                ["url"] = origin + ShopAddress.Product(product.Slug),
                ["price"] = product.Price.Toman * RialPerToman,
                ["priceCurrency"] = "IRR",
                ["priceValidUntil"] = product.Price.Steps[0].EndsAt?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                ["availability"] = $"https://schema.org/{(product.Variants.Any(v => v.IsAvailable) ? "InStock" : "OutOfStock")}",
                ["itemCondition"] = "https://schema.org/NewCondition",
                ["priceSpecification"] = Prices(product),
            }),
            ["aggregateRating"] = reviews.Rating is not { } rating ? null : Node("AggregateRating", new()
            {
                ["ratingValue"] = rating.Average,
                ["reviewCount"] = rating.Count,
                ["bestRating"] = ReviewInput.MaxRating,
                ["worstRating"] = 1,
            }),
            ["review"] = Reviews(latest),
        });
    }

    /// <summary>A review has to say who wrote it, so those without a name are only counted.</summary>
    private static JsonArray? Reviews(IReadOnlyList<ShownReview> reviews)
    {
        var named = reviews.Where(r => r.Name is not null).Select(r => (JsonNode)Node("Review", new()
        {
            ["author"] = Node("Person", new() { ["name"] = r.Name }),
            ["datePublished"] = TehranTime.DayOf(r.WrittenAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["reviewBody"] = r.Text,
            ["reviewRating"] = Node("Rating", new() { ["ratingValue"] = r.Rating, ["bestRating"] = ReviewInput.MaxRating }),
        })).ToArray();
        return named.Length == 0 ? null : new JsonArray(named);
    }

    /// <returns>The price of one metre and the one that is crossed out; null when the price of the offer says it all.</returns>
    private static JsonNode? Prices(ShopProductDetails product)
    {
        JsonObject Price(decimal toman, string? type) => Node("UnitPriceSpecification", new()
        {
            ["priceType"] = type,
            ["price"] = toman * RialPerToman,
            ["priceCurrency"] = "IRR",
            ["referenceQuantity"] = product.SaleUnit != SaleUnit.Metre ? null : Node("QuantitativeValue", new()
            {
                ["value"] = 1,
                ["unitCode"] = Metre,
            }),
        });

        var now = Price(product.Price.Toman, null);
        return product.Price.IsOnSale ? new JsonArray(now, Price(product.Price.ListToman, "https://schema.org/StrikethroughPrice"))
            : product.SaleUnit == SaleUnit.Metre ? now
            : null;
    }

    /// <param name="steps">The names and paths of the way to the page, itself included.</param>
    public JsonObject Breadcrumb(params IEnumerable<(string Name, string Path)> steps) => Page("BreadcrumbList", new()
    {
        ["itemListElement"] = new JsonArray(
        [
            .. steps.Select((step, i) => Node("ListItem", new()
            {
                ["position"] = i + 1,
                ["name"] = step.Name,
                ["item"] = origin + step.Path,
            })),
        ]),
    });

    private static JsonObject Page(string type, Dictionary<string, JsonNode?> properties)
    {
        var page = Node(type, properties);
        page.Insert(0, "@context", "https://schema.org");
        return page;
    }

    /// <summary>What is null is left out.</summary>
    private static JsonObject Node(string type, Dictionary<string, JsonNode?> properties) =>
        new([KeyValuePair.Create<string, JsonNode?>("@type", type), .. properties.Where(p => p.Value is not null)]);

    private static JsonArray? Array(IEnumerable<string> values) =>
        values.Select(v => (JsonNode)v).ToArray() is { Length: > 0 } nodes ? new JsonArray(nodes) : null;

    private string Address(MediaImage image) => origin + MediaEndpoint.AddressOf(image.Id, "lg");

    private static string? International(string? number) =>
        number is ['0', not '0', ..] ? $"+98{number[1..]}" : number;
}
