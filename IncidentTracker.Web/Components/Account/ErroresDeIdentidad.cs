using Microsoft.AspNetCore.Identity;
using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web.Components.Account;

/// <summary>The messages of ASP.NET Core Identity (password rules, duplicated e-mail…) in the current language.</summary>
internal sealed class ErroresDeIdentidad : IdentityErrorDescriber
{
    private static IdentityError Error(string codigo, string descripcion) => new() { Code = codigo, Description = descripcion };

    public override IdentityError DefaultError() =>
        Error(nameof(DefaultError), T("Ocurrió un error inesperado. Inténtalo de nuevo."));

    public override IdentityError ConcurrencyFailure() =>
        Error(nameof(ConcurrencyFailure), T("Otra operación cambió la cuenta. Inténtalo de nuevo."));

    public override IdentityError PasswordMismatch() =>
        Error(nameof(PasswordMismatch), T("La contraseña actual no es correcta."));

    public override IdentityError InvalidToken() =>
        Error(nameof(InvalidToken), T("El enlace o el código no es válido o ya venció."));

    public override IdentityError RecoveryCodeRedemptionFailed() =>
        Error(nameof(RecoveryCodeRedemptionFailed), T("No se pudo usar el código de recuperación."));

    public override IdentityError LoginAlreadyAssociated() =>
        Error(nameof(LoginAlreadyAssociated), T("Ese inicio de sesión externo ya está asociado a otra cuenta."));

    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName), T("El nombre de usuario «{0}» no es válido.", userName));

    public override IdentityError InvalidEmail(string? email) =>
        Error(nameof(InvalidEmail), T("El correo «{0}» no es válido.", email));

    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), T("El nombre de usuario «{0}» ya está en uso.", userName));

    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), T("El correo «{0}» ya está en uso.", email));

    public override IdentityError InvalidRoleName(string? role) =>
        Error(nameof(InvalidRoleName), T("El nombre de rol «{0}» no es válido.", role));

    public override IdentityError DuplicateRoleName(string role) =>
        Error(nameof(DuplicateRoleName), T("El rol «{0}» ya existe.", role));

    public override IdentityError UserAlreadyHasPassword() =>
        Error(nameof(UserAlreadyHasPassword), T("La cuenta ya tiene una contraseña."));

    public override IdentityError UserLockoutNotEnabled() =>
        Error(nameof(UserLockoutNotEnabled), T("Esta cuenta no admite bloqueo."));

    public override IdentityError UserAlreadyInRole(string role) =>
        Error(nameof(UserAlreadyInRole), T("La cuenta ya tiene el rol «{0}».", role));

    public override IdentityError UserNotInRole(string role) =>
        Error(nameof(UserNotInRole), T("La cuenta no tiene el rol «{0}».", role));

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), T("La contraseña debe tener al menos {0} caracteres.", length));

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars), T("La contraseña debe usar al menos {0} caracteres distintos.", uniqueChars));

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), T("La contraseña debe tener al menos un símbolo."));

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), T("La contraseña debe tener al menos un número."));

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), T("La contraseña debe tener al menos una minúscula."));

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), T("La contraseña debe tener al menos una mayúscula."));
}
