using FluentAssertions;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class RbacAndDelegationPolicyTests
{
    [Theory]
    [InlineData(SystemRoles.BoardOfDirectors, PermissionCatalog.Grades.LockOrUnlockGradeSheet, "RBAC_BGD_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.BoardOfDirectors, PermissionCatalog.Eligibility.Manage, "RBAC_BGD_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.BoardOfDirectors, PermissionCatalog.Eligibility.Approve, "RBAC_BGD_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.SystemAdmin, PermissionCatalog.Grades.EnterFinalGrades, "RBAC_ADMIN_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.SystemAdmin, PermissionCatalog.Examination.ManageExams, "RBAC_ADMIN_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.SystemAdmin, PermissionCatalog.Eligibility.Manage, "RBAC_ADMIN_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.SystemAdmin, PermissionCatalog.Eligibility.Approve, "RBAC_ADMIN_SEPARATION_OF_DUTIES")]
    [InlineData(SystemRoles.AcademicAffairs, PermissionCatalog.Eligibility.Manage, "RBAC_QLDT_NO_HOMEROOM_ELIGIBILITY_APPROVAL")]
    [InlineData(SystemRoles.AcademicAffairs, PermissionCatalog.Eligibility.Approve, "RBAC_QLDT_NO_HOMEROOM_ELIGIBILITY_APPROVAL")]
    [InlineData(SystemRoles.StudentAffairs, PermissionCatalog.Eligibility.Manage, "RBAC_STUDENT_AFFAIRS_NO_GRADE_EDIT")]
    [InlineData(SystemRoles.StudentAffairs, PermissionCatalog.Eligibility.Approve, "RBAC_STUDENT_AFFAIRS_NO_GRADE_EDIT")]
    [InlineData(SystemRoles.Faculty, PermissionCatalog.Eligibility.Manage, "RBAC_FACULTY_NO_SHEET_UNLOCK")]
    [InlineData(SystemRoles.Faculty, PermissionCatalog.Eligibility.Approve, "RBAC_FACULTY_NO_SHEET_UNLOCK")]
    [InlineData(SystemRoles.Invigilator, PermissionCatalog.Grades.EnterComponentGrades, "RBAC_INVIGILATOR_NO_GRADE_ENTRY")]
    [InlineData(SystemRoles.Lecturer, PermissionCatalog.Grades.EnterFinalGrades, "RBAC_LECTURER_NO_CP_ENTRY")]
    [InlineData(SystemRoles.Lecturer, PermissionCatalog.Eligibility.Approve, "RBAC_LECTURER_NO_CP_ENTRY")]
    [InlineData(SystemRoles.StudentAffairs, PermissionCatalog.Grades.EnterComponentGrades, "RBAC_STUDENT_AFFAIRS_NO_GRADE_EDIT")]
    [InlineData(SystemRoles.HomeroomTeacher, PermissionCatalog.Grades.LockOrUnlockGradeSheet, "RBAC_STUDENT_AFFAIRS_NO_GRADE_EDIT")]
    [InlineData(SystemRoles.Faculty, PermissionCatalog.Grades.LockOrUnlockGradeSheet, "RBAC_FACULTY_NO_SHEET_UNLOCK")]
    [InlineData(SystemRoles.Student, PermissionCatalog.Identity.ManageStaffAccounts, "RBAC_STUDENT_LEAST_PRIVILEGE")]
    [InlineData(SystemRoles.Student, PermissionCatalog.Eligibility.View, "RBAC_STUDENT_LEAST_PRIVILEGE")]
    public void ValidateRolePermissionsAssignment_Should_Block_Forbidden_Sensitive_Permissions(
        string roleCode,
        string forbiddenPermission,
        string expectedErrorCode)
    {
        var candidatePermissions = PermissionCatalog
            .GetDefaultPermissionsForRole(roleCode)
            .Append(forbiddenPermission)
            .ToList();

        var act = () => PermissionCatalog.ValidateRolePermissionsAssignment(roleCode, candidatePermissions);

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == expectedErrorCode);
    }

    [Fact]
    public void All_Default_Role_Permission_Profiles_Should_Pass_Separation_Of_Duties_Validation()
    {
        foreach (var roleCode in SystemRoles.All)
        {
            var defaults = PermissionCatalog.GetDefaultPermissionsForRole(roleCode);
            var act = () => PermissionCatalog.ValidateRolePermissionsAssignment(roleCode, defaults);
            act.Should().NotThrow($"baseline permissions for role '{roleCode}' must satisfy separation-of-duties invariants");
        }
    }

    [Fact]
    public void TechnicalAdmin_Without_StudentCreatePermission_Should_Not_Be_Allowed_To_Create_Student_Account()
    {
        var adminPerms = PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.SystemAdmin)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var act = () => AccountDelegationPolicy.ValidateAccountCreationAuthority(
            actorPermissions: adminPerms,
            actorFacultyIds: new HashSet<Guid>(),
            actorHomeroomClassIds: new HashSet<Guid>(),
            actorHasInstitutionStudentScope: false,
            targetCategory: AccountCategory.Student,
            targetRoles: [SystemRoles.Student],
            targetScopes: [new ScopeAssignmentSpec(DataScopeType.Class, Guid.NewGuid(), "B1", "Trung đội B1")]);

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "DELEGATION_STUDENT_CREATE_FORBIDDEN");
    }

    [Fact]
    public void HomeroomTeacher_Should_Only_Create_Student_Account_In_Assigned_Class()
    {
        var homeroomPerms = PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.HomeroomTeacher)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var assignedClassId = Guid.NewGuid();
        var otherClassId = Guid.NewGuid();

        // Allowed for assigned class
        var allowedAct = () => AccountDelegationPolicy.ValidateAccountCreationAuthority(
            actorPermissions: homeroomPerms,
            actorFacultyIds: new HashSet<Guid>(),
            actorHomeroomClassIds: new HashSet<Guid> { assignedClassId },
            actorHasInstitutionStudentScope: false,
            targetCategory: AccountCategory.Student,
            targetRoles: [SystemRoles.Student],
            targetScopes: [new ScopeAssignmentSpec(DataScopeType.Class, assignedClassId, "B1", "Trung đội B1")]);
        allowedAct.Should().NotThrow();

        // Rejected for unassigned class
        var forbiddenAct = () => AccountDelegationPolicy.ValidateAccountCreationAuthority(
            actorPermissions: homeroomPerms,
            actorFacultyIds: new HashSet<Guid>(),
            actorHomeroomClassIds: new HashSet<Guid> { assignedClassId },
            actorHasInstitutionStudentScope: false,
            targetCategory: AccountCategory.Student,
            targetRoles: [SystemRoles.Student],
            targetScopes: [new ScopeAssignmentSpec(DataScopeType.Class, otherClassId, "B2", "Trung đội B2")]);

        forbiddenAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "DELEGATION_HOMEROOM_OUT_OF_SCOPE");
    }

    [Fact]
    public void FacultyHead_Should_Only_Create_Lecturer_Account_In_Own_Faculty_And_Cannot_Assign_Qldt_Role()
    {
        var facultyPerms = PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.Faculty)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ownFacultyId = Guid.NewGuid();
        var otherFacultyId = Guid.NewGuid();

        // Allowed for GIANG_VIEN in own faculty
        var allowedAct = () => AccountDelegationPolicy.ValidateAccountCreationAuthority(
            actorPermissions: facultyPerms,
            actorFacultyIds: new HashSet<Guid> { ownFacultyId },
            actorHomeroomClassIds: new HashSet<Guid>(),
            actorHasInstitutionStudentScope: false,
            targetCategory: AccountCategory.Staff,
            targetRoles: [SystemRoles.Lecturer],
            targetScopes: [new ScopeAssignmentSpec(DataScopeType.Faculty, ownFacultyId, "CNTT", "Khoa CNTT")]);
        allowedAct.Should().NotThrow();

        // Rejected for another faculty
        var wrongFacultyAct = () => AccountDelegationPolicy.ValidateAccountCreationAuthority(
            actorPermissions: facultyPerms,
            actorFacultyIds: new HashSet<Guid> { ownFacultyId },
            actorHomeroomClassIds: new HashSet<Guid>(),
            actorHasInstitutionStudentScope: false,
            targetCategory: AccountCategory.Staff,
            targetRoles: [SystemRoles.Lecturer],
            targetScopes: [new ScopeAssignmentSpec(DataScopeType.Faculty, otherFacultyId, "ANM", "Khoa ANM")]);
        wrongFacultyAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "DELEGATION_FACULTY_OUT_OF_SCOPE");

        // Rejected when trying to escalate to QLDT role
        var escalateAct = () => AccountDelegationPolicy.ValidateAccountCreationAuthority(
            actorPermissions: facultyPerms,
            actorFacultyIds: new HashSet<Guid> { ownFacultyId },
            actorHomeroomClassIds: new HashSet<Guid>(),
            actorHasInstitutionStudentScope: false,
            targetCategory: AccountCategory.Staff,
            targetRoles: [SystemRoles.AcademicAffairs],
            targetScopes: [new ScopeAssignmentSpec(DataScopeType.Faculty, ownFacultyId, "CNTT", "Khoa CNTT")]);
        escalateAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "DELEGATION_FACULTY_ROLE_EXCEEDED");
    }
}
