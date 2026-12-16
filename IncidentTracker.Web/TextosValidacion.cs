using static IncidentTracker.Web.Textos;

namespace IncidentTracker.Web;

/// <summary>
/// Messages and field names of the data annotations of the account forms. An attribute cannot call a method,
/// so each one is a property it reads by name (ErrorMessageResourceType / ResourceType) on every validation.
/// </summary>
public static class TextosValidacion
{
    public static string CorreoObligatorio => T("Escribe tu correo electrónico.");
    public static string CorreoNoValido => T("Escribe un correo válido.");
    public static string ContrasenaObligatoria => T("Escribe tu contraseña.");
    public static string ContrasenaNuevaObligatoria => T("Escribe una contraseña.");
    public static string ContrasenaActualObligatoria => T("Escribe tu contraseña actual.");
    public static string LongitudContrasena => T("La contraseña debe tener entre {2} y {1} caracteres.");
    public static string ContrasenasNoCoinciden => T("Las contraseñas no coinciden.");
    public static string NombresObligatorios => T("Los nombres son obligatorios");
    public static string ApellidosObligatorios => T("Los apellidos son obligatorios");
    public static string DemasiadoLargo => T("El campo {0} no puede superar {1} caracteres.");
    public static string CodigoObligatorio => T("Escribe el código.");
    public static string LongitudCodigo => T("El código debe tener entre {2} y {1} caracteres.");
    public static string CodigoRecuperacionObligatorio => T("Escribe un código de recuperación.");
    public static string TelefonoNoValido => T("Escribe un número de teléfono válido.");

    // Field names.
    public static string Nombres => T("Nombres");
    public static string Apellidos => T("Apellidos");
}
