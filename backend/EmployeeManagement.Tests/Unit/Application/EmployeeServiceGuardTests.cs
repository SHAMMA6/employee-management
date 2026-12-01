using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Employees;
using FluentAssertions;
using Moq;

namespace EmployeeManagement.Tests.Unit.Application;

/// <summary>
/// Self and last-admin guards (PLAN D-28) checked before anything is written. The last-admin check runs inside the
/// transaction, after the admin roster lock (so concurrent removals are serialized); the unit of work is strict, so any
/// save that is not expected fails the test.
/// </summary>
public sealed class EmployeeServiceGuardTests
{
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IIdentityService> _identity = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new(MockBehavior.Strict);
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Employee _employee = Employee.Create("Sara", "Ahmed", "+971501234567", "784199012345671", new DateOnly(1990, 1, 15));
    private readonly Guid _employeeId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    public EmployeeServiceGuardTests()
    {
        _employees.Setup(r => r.GetByIdAsync(_employeeId, It.IsAny<CancellationToken>())).ReturnsAsync(_employee);
    }

    [Fact]
    public async Task Deactivate_OwnAccount_IsRefusedWithoutWriting()
    {
        _identity.Setup(i => i.FindByEmployeeIdAsync(_employeeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccount(_userId, "EMP-00002", "a@example.com", EmployeeRole.Admin, true));
        _currentUser.Setup(c => c.UserId).Returns(_userId);

        var result = await CreateService().SetStatusAsync(_employeeId, isActive: false, CancellationToken.None);

        result.Error.Should().Be(EmployeeErrors.CannotModifySelf);
        _employee.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Delete_LastActiveAdmin_IsRefusedWithoutWriting()
    {
        _identity.Setup(i => i.FindByEmployeeIdAsync(_employeeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccount(_userId, "EMP-00002", "a@example.com", EmployeeRole.Admin, true));
        _identity.Setup(i => i.CountOtherActiveAdminsAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(0);
        _currentUser.Setup(c => c.UserId).Returns(Guid.NewGuid());
        RunTransactionsInline();

        var result = await CreateService().DeleteAsync(_employeeId, CancellationToken.None);

        result.Error.Should().Be(EmployeeErrors.LastAdmin);
        _employee.IsDeleted.Should().BeFalse();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Deactivate_Admin_TakesTheRosterLockInsideTheTransactionBeforeCountingAdmins()
    {
        var calls = new List<string>();
        _identity.Setup(i => i.FindByEmployeeIdAsync(_employeeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccount(_userId, "EMP-00002", "a@example.com", EmployeeRole.Admin, true));
        _identity.Setup(i => i.LockAdminRosterAsync(It.IsAny<CancellationToken>())).Callback(() => calls.Add("lock")).Returns(Task.CompletedTask);
        _identity.Setup(i => i.CountOtherActiveAdminsAsync(_userId, It.IsAny<CancellationToken>())).Callback(() => calls.Add("count")).ReturnsAsync(0);
        _currentUser.Setup(c => c.UserId).Returns(Guid.NewGuid());
        _unitOfWork.Setup(u => u.ExecuteResultInTransactionAsync(It.IsAny<Func<CancellationToken, Task<Result<bool>>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<Result<bool>>>, CancellationToken>(async (work, token) =>
            {
                calls.Add("begin");
                var result = await work(token);
                calls.Add("end");
                return result;
            });

        var result = await CreateService().SetStatusAsync(_employeeId, isActive: false, CancellationToken.None);

        result.Error.Should().Be(EmployeeErrors.LastAdmin);
        calls.Should().Equal("begin", "lock", "count", "end");
        _employee.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Delete_AdminWhenAnotherActiveAdminExists_IsAllowedToProceed()
    {
        _identity.Setup(i => i.FindByEmployeeIdAsync(_employeeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserAccount(_userId, "EMP-00002", "a@example.com", EmployeeRole.Admin, true));
        _identity.Setup(i => i.CountOtherActiveAdminsAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _currentUser.Setup(c => c.UserId).Returns(Guid.NewGuid());
        RunTransactionsInline();
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateService().DeleteAsync(_employeeId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _employee.IsDeleted.Should().BeTrue();
        _identity.Verify(i => i.RevokeSessionsAsync(_userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    private void RunTransactionsInline() =>
        _unitOfWork.Setup(u => u.ExecuteResultInTransactionAsync(It.IsAny<Func<CancellationToken, Task<Result<bool>>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<Result<bool>>>, CancellationToken>((work, token) => work(token));

    private EmployeeService CreateService()
    {
        var clock = new Mock<IBusinessClock>();
        clock.Setup(c => c.Now()).Returns(new BusinessNow(new DateTime(2026, 12, 2, 4, 0, 0, DateTimeKind.Utc), default, new DateOnly(2026, 12, 2), new TimeOnly(8, 0)));
        return new EmployeeService(
            _employees.Object,
            Mock.Of<IEmployeeQueries>(),
            _identity.Object,
            _unitOfWork.Object,
            Mock.Of<IAuditScope>(),
            _currentUser.Object,
            clock.Object,
            Microsoft.Extensions.Options.Options.Create(new EmployeeOptions()));
    }
}
