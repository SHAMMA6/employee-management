using EmployeeManagement.Application.Common;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Application;

public sealed class ResultAndPagingTests
{
    private static readonly Error Conflict = Error.Conflict("employee.national_id_taken", "An employee with this National ID already exists.", "nationalId");

    [Fact]
    public void Result_FromValue_IsSuccessWithTheValue()
    {
        Result<int> result = 42;

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(42);
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Result_FromError_IsFailureAndHidesTheValue()
    {
        Result<int> result = Conflict;

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Conflict);
        result.Invoking(r => r.Value).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ConflictError_WithField_ExposesTheMessageUnderThatField()
    {
        Conflict.Type.Should().Be(ErrorType.Conflict);
        Conflict.FieldErrors.Should().ContainKey("nationalId").WhoseValue.Should().Equal(Conflict.Message);
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, 500, 1, 100)]
    [InlineData(3, 25, 3, 25)]
    public void PagedRequest_Normalize_ClampsPageAndPageSize(int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        var normalized = new PagedRequest { Page = page, PageSize = pageSize, Search = "  sara  ", SortBy = " " }.Normalize();

        normalized.Page.Should().Be(expectedPage);
        normalized.PageSize.Should().Be(expectedPageSize);
        normalized.Search.Should().Be("sara");
        normalized.SortBy.Should().BeNull();
    }

    [Fact]
    public void PagedRequest_Skip_IsZeroBasedFromThePage()
    {
        new PagedRequest { Page = 3, PageSize = 25 }.Skip.Should().Be(50);
    }

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(25, 10, 3)]
    [InlineData(30, 10, 3)]
    public void PagedResult_TotalPages_RoundsUp(int totalCount, int pageSize, int expectedPages)
    {
        new PagedResult<string>([], 1, pageSize, totalCount).TotalPages.Should().Be(expectedPages);
    }
}
