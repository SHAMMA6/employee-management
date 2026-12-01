using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Auditing;
using EmployeeManagement.Domain.Common;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Domain.Shared;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Employees;

/// <summary>Employee and account lifecycle (PLAN §7.6, D-07, D-08, D-28). Requests arrive already validated.</summary>
public sealed class EmployeeService(
    IEmployeeRepository employees,
    IEmployeeQueries queries,
    IIdentityService identity,
    IUnitOfWork unitOfWork,
    IAuditScope auditScope,
    ICurrentUser currentUser,
    IBusinessClock clock,
    IOptions<EmployeeOptions> options)
{
    private const string UserEmailIndex = "UX_Users_NormalizedEmail";
    private const string NationalIdIndex = "UX_Employees_NationalId";

    private DateOnly Today => clock.Now().Date;

    public Task<PagedResult<EmployeeListItem>> ListAsync(EmployeeListQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, Today, cancellationToken);

    public async Task<Result<EmployeeDetails>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await queries.GetDetailsAsync(id, Today, cancellationToken) is { } details ? details : EmployeeErrors.NotFound;

    /// <summary>The caller's own profile; the employee ID comes from the token only.</summary>
    public async Task<Result<MyProfile>> GetMyProfileAsync(CancellationToken cancellationToken) =>
        currentUser.EmployeeId is { } employeeId && await queries.GetMyProfileAsync(employeeId, Today, cancellationToken) is { } profile
            ? profile
            : EmployeeErrors.NotFound;

    /// <summary>Creates the employee (sequence number) and its account in one transaction; returns a one-time temporary password.</summary>
    public async Task<Result<CreateEmployeeResponse>> CreateAsync(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var nationalId = NationalIdMasker.Normalize(request.NationalId);
        var email = request.Email.Trim();

        // Friendly pre-checks; the unique indexes remain the final defense against races.
        if (await employees.NationalIdExistsAsync(nationalId, null, cancellationToken))
        {
            return EmployeeErrors.NationalIdTaken;
        }

        if (await identity.EmailInUseAsync(email, null, cancellationToken))
        {
            return EmployeeErrors.EmailTaken;
        }

        var temporaryPassword = TemporaryPasswordGenerator.Generate();
        Result<Guid> created;
        try
        {
            created = await unitOfWork.ExecuteResultInTransactionAsync(
                async token =>
                {
                    var employee = Employee.Create(
                        request.FirstName,
                        request.LastName,
                        NormalizePhone(request.PhoneNumber),
                        nationalId,
                        request.DateOfBirth,
                        request.IsActive);
                    employees.Add(employee);
                    await unitOfWork.SaveChangesAsync(token);

                    var account = await identity.CreateUserAsync(
                        new NewUserAccount(employee.EmployeeNumber, email, employee.Id, request.Role, request.IsActive, MustChangePassword: true),
                        temporaryPassword,
                        token);
                    return account.IsSuccess ? Result<Guid>.Success(employee.Id) : Result<Guid>.Failure(account.Error!);
                },
                cancellationToken);
        }
        catch (UniqueConstraintViolationException exception) when (MapUniqueViolation(exception) is { } error)
        {
            return error;
        }

        if (created.IsFailure)
        {
            return created.Error!;
        }

        var details = await queries.GetDetailsAsync(created.Value, Today, cancellationToken);
        return new CreateEmployeeResponse(details!, temporaryPassword);
    }

    public async Task<Result<EmployeeDetails>> UpdateAsync(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await employees.GetByIdAsync(id, cancellationToken) is not { } employee)
        {
            return EmployeeErrors.NotFound;
        }

        if (await identity.FindByEmployeeIdAsync(id, cancellationToken) is not { } account)
        {
            return EmployeeErrors.AccountMissing;
        }

        if (!RowVersionCodec.TryDecode(request.RowVersion, out var rowVersion) || !rowVersion.AsSpan().SequenceEqual(employee.RowVersion))
        {
            return EmployeeErrors.ConcurrencyConflict;
        }

        var nationalId = NationalIdMasker.Normalize(request.NationalId);
        if (nationalId != employee.NationalId && await employees.NationalIdExistsAsync(nationalId, id, cancellationToken))
        {
            return EmployeeErrors.NationalIdTaken;
        }

        var email = request.Email.Trim();
        var emailChanged = !string.Equals(email, account.Email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged && await identity.EmailInUseAsync(email, account.UserId, cancellationToken))
        {
            return EmployeeErrors.EmailTaken;
        }

        var roleChanged = request.Role != account.Role;
        employees.UseClientRowVersion(employee, rowVersion);
        try
        {
            var updated = await unitOfWork.ExecuteResultInTransactionAsync(
                async token =>
                {
                    if (roleChanged && request.Role != EmployeeRole.Admin && await CheckLastAdminAsync(id, token) is { } guardError)
                    {
                        return Result<bool>.Failure(guardError);
                    }

                    employee.UpdateDetails(request.FirstName, request.LastName, NormalizePhone(request.PhoneNumber), nationalId, request.DateOfBirth);
                    if (emailChanged)
                    {
                        RecordChange(AuditAction.Updated, id, "Email", account.Email, email);
                    }

                    if (roleChanged)
                    {
                        RecordChange(AuditAction.RoleChanged, id, "Role", account.Role.ToString(), request.Role.ToString());
                    }

                    await unitOfWork.SaveChangesAsync(token);

                    var accountUpdate = await identity.UpdateAccountAsync(account.UserId, email, request.Role, token);
                    if (accountUpdate.IsFailure)
                    {
                        return Result<bool>.Failure(accountUpdate.Error!);
                    }

                    if (roleChanged)
                    {
                        // New role takes effect at the next sign-in.
                        await identity.RevokeSessionsAsync(account.UserId, token);
                    }

                    return Result<bool>.Success(true);
                },
                cancellationToken);

            if (updated.IsFailure)
            {
                return updated.Error!;
            }
        }
        catch (ConcurrencyConflictException)
        {
            return EmployeeErrors.ConcurrencyConflict;
        }
        catch (UniqueConstraintViolationException exception) when (MapUniqueViolation(exception) is { } error)
        {
            return error;
        }

        return (await queries.GetDetailsAsync(id, Today, cancellationToken))!;
    }

    /// <summary>Activate or deactivate the profile and the account together. Deactivation signs the user out everywhere.</summary>
    public async Task<Result<EmployeeDetails>> SetStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        if (await employees.GetByIdAsync(id, cancellationToken) is not { } employee)
        {
            return EmployeeErrors.NotFound;
        }

        var account = await identity.FindByEmployeeIdAsync(id, cancellationToken);
        if (!isActive && IsSelf(id, account))
        {
            return EmployeeErrors.CannotModifySelf;
        }

        var changed = await unitOfWork.ExecuteResultInTransactionAsync(
            async token =>
            {
                if (!isActive && await CheckLastAdminAsync(id, token) is { } guardError)
                {
                    return Result<bool>.Failure(guardError);
                }

                if (isActive)
                {
                    employee.Activate();
                }
                else
                {
                    employee.Deactivate();
                }

                await unitOfWork.SaveChangesAsync(token);
                if (account is not null)
                {
                    await identity.SetActiveAsync(account.UserId, isActive, token);
                    if (!isActive)
                    {
                        await identity.RevokeSessionsAsync(account.UserId, token);
                    }
                }

                return Result<bool>.Success(true);
            },
            cancellationToken);

        if (changed.IsFailure)
        {
            return changed.Error!;
        }

        return (await queries.GetDetailsAsync(id, Today, cancellationToken))!;
    }

    /// <summary>Soft delete (PLAN D-07): hidden everywhere, sign-in blocked, sessions revoked; attendance and audit kept.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await employees.GetByIdAsync(id, cancellationToken) is not { } employee)
        {
            return EmployeeErrors.NotFound;
        }

        var account = await identity.FindByEmployeeIdAsync(id, cancellationToken);
        if (IsSelf(id, account))
        {
            return EmployeeErrors.CannotModifySelf;
        }

        var deleted = await unitOfWork.ExecuteResultInTransactionAsync(
            async token =>
            {
                if (await CheckLastAdminAsync(id, token) is { } guardError)
                {
                    return Result<bool>.Failure(guardError);
                }

                employee.SoftDelete(currentUser.UserId ?? SystemUser.Id, clock.Now().Utc);
                await unitOfWork.SaveChangesAsync(token);
                if (account is not null)
                {
                    await identity.SetActiveAsync(account.UserId, isActive: false, token);
                    await identity.RevokeSessionsAsync(account.UserId, token);
                }

                return Result<bool>.Success(true);
            },
            cancellationToken);

        return deleted.IsSuccess ? Result.Success() : deleted.Error!;
    }

    /// <summary>New temporary password (returned once), must be changed at next sign-in, unlocks and signs out everywhere.</summary>
    public async Task<Result<ResetPasswordResponse>> ResetPasswordAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await employees.GetByIdAsync(id, cancellationToken) is null)
        {
            return EmployeeErrors.NotFound;
        }

        if (await identity.FindByEmployeeIdAsync(id, cancellationToken) is not { } account)
        {
            return EmployeeErrors.AccountMissing;
        }

        var temporaryPassword = TemporaryPasswordGenerator.Generate();
        var reset = await unitOfWork.ExecuteResultInTransactionAsync(
            async token =>
            {
                var result = await identity.ResetPasswordAsync(account.UserId, temporaryPassword, token);
                if (result.IsFailure)
                {
                    return Result<bool>.Failure(result.Error!);
                }

                auditScope.Record(AuditAction.PasswordReset, nameof(Employee), id.ToString());
                await unitOfWork.SaveChangesAsync(token);
                await identity.RevokeSessionsAsync(account.UserId, token);
                return Result<bool>.Success(true);
            },
            cancellationToken);

        return reset.IsSuccess ? new ResetPasswordResponse(temporaryPassword) : reset.Error!;
    }

    private bool IsSelf(Guid employeeId, UserAccount? account) =>
        currentUser.EmployeeId == employeeId || (account is not null && account.UserId == currentUser.UserId);

    /// <summary>
    /// Last-admin guard (D-28) for an operation that removes the employee's admin rights. Runs inside the transaction,
    /// after the admin roster lock, and re-reads the account: two admins removing each other at the same time are
    /// serialized, and the second one sees the first one's committed result instead of a stale count.
    /// </summary>
    private async Task<Error?> CheckLastAdminAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        await identity.LockAdminRosterAsync(cancellationToken);
        var account = await identity.FindByEmployeeIdAsync(employeeId, cancellationToken);
        var isLastActiveAdmin = account is { Role: EmployeeRole.Admin, IsActive: true }
            && await identity.CountOtherActiveAdminsAsync(account.UserId, cancellationToken) == 0;
        return isLastActiveAdmin ? EmployeeErrors.LastAdmin : null;
    }

    private void RecordChange(AuditAction action, Guid employeeId, string field, string oldValue, string newValue) =>
        auditScope.Record(
            action,
            nameof(Employee),
            employeeId.ToString(),
            new Dictionary<string, object?> { [field] = oldValue },
            new Dictionary<string, object?> { [field] = newValue });

    private string NormalizePhone(string phoneNumber) =>
        PhoneNumberNormalizer.TryNormalize(phoneNumber, options.Value.DefaultPhoneRegion, out var e164)
            ? e164
            : throw new InvalidOperationException("Phone numbers are validated before reaching the service.");

    private static Error? MapUniqueViolation(UniqueConstraintViolationException exception) => exception.ConstraintName switch
    {
        NationalIdIndex => EmployeeErrors.NationalIdTaken,
        UserEmailIndex => EmployeeErrors.EmailTaken,
        _ => null,
    };
}
