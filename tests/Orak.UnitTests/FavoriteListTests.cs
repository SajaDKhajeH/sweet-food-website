using Orak.Modules.Shop.Services;

namespace Orak.UnitTests;

[Trait("Feature", "F-SHP-80")]
public sealed class FavoriteListTests
{
    private static readonly Guid A = Guid.Parse("0198e6a0-0000-7000-8000-00000000000a");
    private static readonly Guid B = Guid.Parse("0198e6a0-0000-7000-8000-00000000000b");

    [Fact]
    public void Text_KeepsTheProductsWithTheNewestFirst()
    {
        var list = FavoriteList.Parse(null);
        list.TryAdd(A).ShouldBeTrue();
        list.TryAdd(B).ShouldBeTrue();
        list.TryAdd(A).ShouldBeTrue();

        list.Products.ShouldBe([B, A]);
        FavoriteList.Parse(list.ToString()).Products.ShouldBe([B, A]);

        list.Remove(B);
        list.Remove(B);
        list.Products.ShouldBe([A]);
    }

    [Fact]
    public void Full_TakesNoMoreAndFitsIntoACookie()
    {
        var list = FavoriteList.Parse(null);
        for (var i = 0; i < FavoriteList.MaxCount; i++)
        {
            list.TryAdd(Guid.CreateVersion7()).ShouldBeTrue();
        }

        list.TryAdd(A).ShouldBeFalse();
        list.TryAdd(list.Products[50]).ShouldBeTrue("it is there already");
        list.Products.Count.ShouldBe(FavoriteList.MaxCount);
        list.ToString().Length.ShouldBeLessThan(3000);
        list.ToString().ShouldMatch("^[A-Za-z0-9_.-]+$");

        var kept = list.Products.Take(3).ToList();
        list.KeepOnly(kept);
        list.Products.ShouldBe(kept);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("....")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAA==")]
    [InlineData("AAAAAAAAAA AAAAAAAAAAA")]
    [InlineData("0198e6a0000070008000000000000a")]
    public void Text_ThatSomebodyChanged_IsLeftOut(string text)
    {
        FavoriteList.Parse(text).Products.ShouldBeEmpty();
        var good = FavoriteList.Parse(null);
        good.TryAdd(A);
        FavoriteList.Parse($"{text}.{good}.{good}").Products.ShouldBe([A]);
    }

    [Fact]
    public void Text_ThatIsTooLong_IsCut() =>
        FavoriteList.Parse(string.Join('.', Enumerable.Range(0, 5000).Select(_ => Convert.ToBase64String(Guid.NewGuid().ToByteArray())[..22])))
            .Products.Count.ShouldBeLessThanOrEqualTo(FavoriteList.MaxCount);
}
