using System.Security.Cryptography;
using System.Text;
using ReferenciaFactory.Classes;

namespace ExecutorService.Processo;

/// <summary>
/// Senhas de conexão: criptografadas com DPAPI (só este usuário, neste computador).
/// Usa o SecretBox do ReferenciaFactory ("dpapi:..."), mas ainda lê o formato antigo do Integrador (base64 puro).
/// </summary>
public static class Segredos
{
    public static string Proteger(string texto) => SecretBox.Protect(texto);

    public static string Revelar(string? protegido)
    {
        if (string.IsNullOrEmpty(protegido)) return "";
        if (protegido.StartsWith("dpapi:", StringComparison.Ordinal)) return SecretBox.Unprotect(protegido);
        try   // formato antigo do Integrador
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protegido), null, DataProtectionScope.CurrentUser));
        }
        catch { return ""; }
    }
}
