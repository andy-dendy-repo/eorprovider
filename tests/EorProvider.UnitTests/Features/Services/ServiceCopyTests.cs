using EorProvider.Api.Domain;
using EorProvider.Api.Features.Services.GetService;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Features.Services;

public sealed class ServiceCopyTests
{
    private static readonly DateOnly Nov20 = new(2026, 11, 20);
    private static readonly ServiceText Cor = ServiceCopy.For("contractor-of-record")!;
    private static readonly ServiceText Eor = ServiceCopy.For("employer-of-record")!;

    private static readonly ServiceStats None = new(0, 0, null, null, null, null);
    private static readonly ServiceStats Unpriced = new(3, 0, null, null, null, Nov20);
    private static readonly ServiceStats OnePriced = new(2, 1, 599, 599, 599, Nov20);
    private static readonly ServiceStats SomePriced = new(4, 3, 100, 231, 400, Nov20);
    private static readonly ServiceStats AllPriced = new(3, 3, 100, 231, 400, Nov20);
    private static readonly ServiceStats Large = new(1234, 987, 1, 1500, 12000, Nov20);
    private static readonly ServiceStats OneUnpriced = new(1, 0, null, null, null, Nov20);
    private static readonly ServiceStats OnlyPriced = new(1, 1, 599, 599, 599, Nov20);

    /// <summary>Provider count, priced count and price range shapes that occur with at least one provider.</summary>
    private static readonly (int Providers, int Priced, int Min, int Max)[] Shapes =
    [
        (1, 0, 0, 0), (1, 1, 1, 1), (1, 1, 99999, 99999), (2, 0, 0, 0), (2, 1, 5, 5), (2, 2, 1, 99999), (3, 0, 0, 0), (3, 3, 100, 400),
        (9, 4, 29, 799), (10, 10, 1, 9), (19, 12, 100, 400), (99, 1, 1000, 1000), (100, 50, 1, 12000), (999, 998, 99999, 99999),
        (1234, 987, 1, 12000), (9999, 0, 0, 0), (9999, 9999, 99999, 99999),
    ];

    public static TheoryData<string, int, int, int, int> SlugsAndShapes()
    {
        var data = new TheoryData<string, int, int, int, int>();
        foreach (var page in ServicePages.All)
        {
            foreach (var (providers, priced, min, max) in Shapes)
            {
                data.Add(page.Slug, providers, priced, min, max);
            }
        }

        return data;
    }

    private static ServiceStats Stats(int providers, int priced, int min, int max) =>
        priced == 0
            ? new ServiceStats(providers, 0, null, null, null, Nov20)
            : new ServiceStats(providers, priced, min, (min + max) / 2, max, Nov20);

    public static TheoryData<string> PageSlugs() => new(ServicePages.All.Select(p => p.Slug));

    public static TheoryData<string, int> SlugsAndStats()
    {
        var data = new TheoryData<string, int>();
        foreach (var page in ServicePages.All)
        {
            for (var i = 0; i < AllStats.Length; i++)
            {
                data.Add(page.Slug, i);
            }
        }

        return data;
    }

    private static readonly ServiceStats[] AllStats = [None, Unpriced, OnePriced, SomePriced, AllPriced, Large];

    // ---- For ----

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public void For_EveryServicePage_HasCopy(string slug) =>
        ServiceCopy.For(slug).ShouldNotBeNull();

    [Theory]
    [InlineData("hris")]
    [InlineData("eor")]
    [InlineData("payroll")]
    public void For_ServiceWithoutPage_ReturnsNull(string slug) =>
        ServiceCopy.For(slug).ShouldBeNull();

    [Fact]
    public void For_UpperCaseSlug_ReturnsSameCopy() =>
        ServiceCopy.For("PEO").ShouldBeSameAs(ServiceCopy.For("peo"));

    [Fact]
    public void For_ContractorOfRecord_ComparesPerContractor() =>
        Cor.Unit.ShouldBe("per contractor per month");

    // ---- Lead ----

    [Fact]
    public void Lead_NoProviders_SaysNoneListedWithoutDate() =>
        ServiceCopy.Lead(Cor, None).ShouldBe("No provider in our directory lists contractor of record (COR) yet.");

    [Fact]
    public void Lead_SomePriced_GivesCountRangeMedianAndDate() =>
        ServiceCopy.Lead(Cor, SomePriced).ShouldBe(
            "4 providers list contractor of record (COR); the 3 that publish a price charge from $100 to $400 per contractor per month "
            + "(median $231). Data checked 20 Nov 2026.");

    [Fact]
    public void Lead_AllPriced_SaysAllPublish() =>
        ServiceCopy.Lead(Cor, AllPriced).ShouldStartWith("3 providers list contractor of record (COR); all 3 publish a price, from $100 to $400");

    [Fact]
    public void Lead_OnePriced_GivesThatPrice() =>
        ServiceCopy.Lead(Eor, OnePriced).ShouldBe(
            "2 providers list employer of record (EOR); 1 publishes a price: $599 per employee per month. Data checked 20 Nov 2026.");

    [Fact]
    public void Lead_NonePriced_SaysNotPublished() =>
        ServiceCopy.Lead(Cor, Unpriced).ShouldBe(
            "3 providers list contractor of record (COR); their prices are not published. Data checked 20 Nov 2026.");

    [Fact]
    public void Lead_OneUnpricedProvider_UsesSingular() =>
        ServiceCopy.Lead(Cor, OneUnpriced).ShouldBe(
            "1 provider lists contractor of record (COR); its price is not published. Data checked 20 Nov 2026.");

    [Fact]
    public void Lead_OnePricedProvider_UsesSingularVerb() =>
        ServiceCopy.Lead(Cor, new ServiceStats(1, 1, 100, 100, 100, Nov20)).ShouldStartWith(
            "1 provider lists contractor of record (COR); 1 publishes a price: $100 per contractor per month.");

    [Fact]
    public void Lead_LargeAmounts_UseThousandsSeparator() =>
        ServiceCopy.Lead(Cor, Large).ShouldContain("from $1 to $12,000 per contractor per month (median $1,500)");

    // ---- Description and title ----

    [Theory]
    [MemberData(nameof(SlugsAndStats))]
    public void Description_AnyData_AtMost160Characters(string slug, int statsIndex) =>
        ServiceCopy.Description(ServiceCopy.For(slug)!, AllStats[statsIndex]).Length.ShouldBeLessThanOrEqualTo(ServiceCopy.MaxDescriptionLength);

    [Theory]
    [MemberData(nameof(SlugsAndShapes))]
    public void Description_WithProviders_Between120And160Characters(string slug, int providers, int priced, int min, int max)
    {
        var description = ServiceCopy.Description(ServiceCopy.For(slug)!, Stats(providers, priced, min, max));

        description.Length.ShouldBeInRange(ServiceCopy.MinDescriptionLength, ServiceCopy.MaxDescriptionLength, description);
    }

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public void Description_OneUnpricedProvider_UsesSingular(string slug)
    {
        var description = ServiceCopy.Description(ServiceCopy.For(slug)!, OneUnpriced);

        description.ShouldNotContain("1 providers", Case.Sensitive);
        description.ShouldNotContain("prices", Case.Sensitive);
        description.ShouldNotContain("their", Case.Sensitive);
    }

    [Fact]
    public void Description_SomePriced_HasTheNumbersAndDate()
    {
        var description = ServiceCopy.Description(Cor, SomePriced);

        description.ShouldContain("4 providers");
        description.ShouldContain("$100-$400");
        description.ShouldContain("(median $231)");
        description.ShouldEndWith("Data checked 20 Nov 2026.");
    }

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public void Title_ThreeDigitProviderCount_FitsMaxLength(string slug)
    {
        var text = ServiceCopy.For(slug)!;

        var title = ServiceCopy.Title(text, 999, 2026);

        title.Length.ShouldBeLessThanOrEqualTo(ServiceCopy.MaxTitleLength);
        title.ShouldStartWith($"{text.TitleName}: 999 compared on price (2026)");
    }

    [Fact]
    public void Title_ShortEnough_KeepsSiteName() =>
        ServiceCopy.Title(ServiceCopy.For("peo")!, 12, 2026).ShouldBe("PEO providers: 12 compared on price (2026) | EOR Provider");

    [Fact]
    public void Title_TooLongWithSiteName_DropsIt() =>
        ServiceCopy.Title(Cor, 19, 2026).ShouldBe("Contractor of record providers: 19 compared on price (2026)");

    // ---- FAQ ----

    [Theory]
    [MemberData(nameof(SlugsAndStats))]
    public void Faq_AnyData_HasFourOrFiveDistinctQuestions(string slug, int statsIndex)
    {
        var stats = AllStats[statsIndex];

        var faq = ServiceCopy.Faq(ServiceCopy.For(slug)!, stats, Rows(stats.ProviderCount));

        faq.Count.ShouldBeInRange(4, 5);
        faq.Select(f => f.Question).ShouldBeUnique();
        faq.ShouldAllBe(f => f.Question.EndsWith('?') && f.Answer.Length > 0);
    }

    [Fact]
    public void Faq_EorWithProviders_AddsEntityModelQuestion() =>
        ServiceCopy.Faq(Eor, SomePriced, Rows(4)).Select(f => f.Question).ShouldContain("Do employer of record providers own their local entities?");

    [Fact]
    public void Faq_EorWithoutProviders_HasNoEntityModelQuestion() =>
        ServiceCopy.Faq(Eor, None, []).Count.ShouldBe(4);

    [Fact]
    public void Faq_OtherService_HasNoEntityModelQuestion() =>
        ServiceCopy.Faq(Cor, SomePriced, Rows(4)).Count.ShouldBe(4);

    [Fact]
    public void Faq_CostAnswer_UsesStatsNumbers() =>
        ServiceCopy.Faq(Cor, SomePriced, Rows(4))[1].Answer.ShouldBe(
            "Published COR prices run from $100 to $400 per contractor per month, with a median of $231 across the 3 providers that "
            + "publish one; the other 1 do not publish a price. Data checked 20 Nov 2026.");

    [Fact]
    public void Faq_CountAnswer_UsesProviderAndPricedCounts() =>
        ServiceCopy.Faq(Cor, SomePriced, Rows(4))[2].Answer.ShouldBe(
            "4 providers in our directory list contractor of record (COR) as a service, and 3 of them publish a price per contractor per month."
            + " Data checked 20 Nov 2026.");

    [Fact]
    public void Faq_DefinitionAnswer_IsTheDefinition() =>
        ServiceCopy.Faq(Cor, SomePriced, Rows(4))[0].ShouldBe(new ServiceFaq(Cor.FaqWhat, Cor.Definition));

    [Fact]
    public void Faq_EntityAnswer_CountsEachModel()
    {
        ServiceProviderRow[] rows =
        [
            Row("a", EntityModel.OwnedEntities), Row("b", EntityModel.OwnedEntities), Row("c", EntityModel.Partner), Row("d", EntityModel.Unknown),
        ];

        ServiceCopy.Faq(Eor, SomePriced, rows)[^1].Answer.ShouldBe(
            "Not always. Of the 4 providers listed here, 2 use owned local entities and 1 uses a partner network; 1 does not publish it. "
            + "Each provider page shows its entity model and, where published, the countries it serves through its own entities.");
    }

    [Theory]
    [InlineData("contractor-of-record")]
    [InlineData("global-payroll")]
    [InlineData("peo")]
    public void Faq_NonEorPage_HasNoEntityModelQuestion(string slug) =>
        ServiceCopy.Faq(ServiceCopy.For(slug)!, SomePriced, Rows(4)).Select(f => f.Question)
            .ShouldNotContain("Do employer of record providers own their local entities?");

    [Fact]
    public void Faq_OtherPageWithEorLabel_HasNoEntityModelQuestion() =>
        ServiceCopy.Faq(Cor with { PriceLabel = "EOR" }, SomePriced, Rows(4)).Count.ShouldBe(4);

    [Fact]
    public void Faq_OneUnpricedProvider_CostAnswerUsesSingular() =>
        ServiceCopy.Faq(Cor, OneUnpriced, Rows(1))[1].Answer.ShouldBe(
            "The 1 provider listed here does not publish a COR price per contractor per month. Data checked 20 Nov 2026.");

    [Fact]
    public void Faq_OnePricedProvider_CostAnswerUsesSingular() =>
        ServiceCopy.Faq(Cor, OnlyPriced, Rows(1))[1].Answer.ShouldBe(
            "The 1 provider listed here publishes a COR price: $599 per contractor per month. Data checked 20 Nov 2026.");

    [Fact]
    public void Faq_OneUnpricedProvider_CountAnswerUsesSingular() =>
        ServiceCopy.Faq(Cor, OneUnpriced, Rows(1))[2].Answer.ShouldBe(
            "1 provider in our directory lists contractor of record (COR) as a service, and it does not publish a price per contractor per month."
            + " Data checked 20 Nov 2026.");

    [Fact]
    public void Faq_OnePricedProvider_CountAnswerUsesSingular() =>
        ServiceCopy.Faq(Cor, OnlyPriced, Rows(1))[2].Answer.ShouldBe(
            "1 provider in our directory lists contractor of record (COR) as a service, and it publishes a price per contractor per month."
            + " Data checked 20 Nov 2026.");

    [Fact]
    public void Faq_OneProviderWithModel_EntityAnswerNamesItsModel() =>
        ServiceCopy.Faq(Eor, OnlyPriced, [Row("a", EntityModel.Partner)])[^1].Answer.ShouldBe(
            "Not always. The 1 provider listed here uses a partner network. "
            + "Each provider page shows its entity model and, where published, the countries it serves through its own entities.");

    [Fact]
    public void Faq_OneProviderWithoutModel_EntityAnswerSaysNotPublished() =>
        ServiceCopy.Faq(Eor, OnlyPriced, [Row("a", EntityModel.Unknown)])[^1].Answer.ShouldBe(
            "Not always. The 1 provider listed here does not publish its entity model. "
            + "Each provider page shows its entity model and, where published, the countries it serves through its own entities.");

    // ---- Price and TrimToWord ----

    [Fact]
    public void Price_Null_IsNotPublished() =>
        ServiceCopy.Price(null).ShouldBe("Not published");

    [Fact]
    public void Price_Amount_IsDollarsWithSeparator() =>
        ServiceCopy.Price(1500).ShouldBe("$1,500");

    [Fact]
    public void TrimToWord_LongText_CutsAtWordWithEllipsis() =>
        ServiceCopy.TrimToWord("alpha beta gamma delta", 12).ShouldBe("alpha beta…");

    [Fact]
    public void TrimToWord_ShortText_Unchanged() =>
        ServiceCopy.TrimToWord("alpha beta", 12).ShouldBe("alpha beta");

    private static ServiceProviderRow[] Rows(int count) =>
        Enumerable.Range(0, count).Select(i => Row($"p{i}", EntityModel.OwnedEntities)).ToArray();

    private static ServiceProviderRow Row(string slug, EntityModel model) =>
        new(slug, slug, null, null, null, null, model, new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero));
}
