using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EorProvider.UnitTests.Infrastructure.Web;

public sealed class AdminResultTests
{
    [Fact]
    public void CopyErrorsTo_DefaultPrefix_KeysByInputField()
    {
        var modelState = new ModelStateDictionary();

        AdminResult.Invalid<int>("sourceUrl", "Bad URL.").CopyErrorsTo(modelState);

        modelState["Input.SourceUrl"].ShouldNotBeNull().Errors.Single().ErrorMessage.ShouldBe("Bad URL."); // keys are case-insensitive
    }

    [Fact]
    public void CopyErrorsTo_EmptyField_IsModelLevelError()
    {
        var modelState = new ModelStateDictionary();

        AdminResult.Invalid<int>("", "Whole form.").CopyErrorsTo(modelState);

        modelState[string.Empty].ShouldNotBeNull().Errors.Single().ErrorMessage.ShouldBe("Whole form.");
    }

    [Fact]
    public void CopyErrorsTo_NoPrefix_KeysByField()
    {
        var modelState = new ModelStateDictionary();

        AdminResult.Invalid<int>("code", "Unknown.").CopyErrorsTo(modelState, prefix: "");

        modelState.ContainsKey("code").ShouldBeTrue();
    }

    [Fact]
    public void Failed_NotFound_KeepsOutcome() =>
        AdminResult.NotFound<int>().Failed<string>().Outcome.ShouldBe(AdminOutcome.NotFound);

    [Fact]
    public void Failed_Invalid_KeepsErrors() =>
        AdminResult.Invalid<int>("name", "Taken.").Failed<string>().Errors["name"].ShouldBe(["Taken."]);

    [Fact]
    public void Failed_Ok_Throws() =>
        Should.Throw<InvalidOperationException>(() => AdminResult.Ok(1).Failed<string>());
}
