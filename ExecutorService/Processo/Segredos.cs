using System.Security.Cryptography;
using System.Text;
using ReferenciaFactory.Classes;

namespace ExecutorService.Processo;

public static class Segredos
{
    public static string Proteger(string texto) => SecretBox.Protect(texto);

    public static string Revelar(string? protegido)
    {
        if (string.IsNullOrEmpty(protegido)) return "";
        if (protegido.StartsWith("dpapi:", StringComparison.Ordinal)) return SecretBox.Unprotect(protegido);
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protegido), null, DataProtectionScope.CurrentUser));
        }
        catch { return ""; }
    }
}
