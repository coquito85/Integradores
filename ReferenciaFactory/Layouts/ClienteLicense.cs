using System.Security.Cryptography;
using System.Text;
using ReferenciaStandard.Helpers;

namespace ReferenciaFactory.Layouts
{
    public sealed class ClienteLicense
    {
        public int Versao { get; set; } = 1;

        public string ClienteId { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Cns_Cnpj { get; set; } = "";
        public string CodigoIbge { get; set; } = "";

        public string ResponsavelNome { get; set; } = "";
        public string ResponsavelCargo { get; set; } = "";
        public string ResponsavelEmail { get; set; } = "";

        public string EmitidoEm { get; set; } = "";
        public string SolicitadoEm { get; set; } = "";
        public string ValidoDe { get; set; } = "";
        public string Validade { get; set; } = "";
        public string Competencia { get; set; } = "";

        public string PrestadoraNome { get; set; } = "";
        public string PrestadoraCnpj { get; set; } = "";
        public string PrestadoraResponsavel { get; set; } = "";

        public int DiasContratados { get; set; }
        public string SolicitacaoId { get; set; } = "";

        public string ChavePublica { get; set; } = "";
        public string ChaveId { get; set; } = "";
        public string Maquina { get; set; } = "";

        public List<string> Layouts { get; set; } = new();

 
        public string TipoServico { get; set; } = "";
        public decimal ValorMensal { get; set; }
        public decimal ValorMensalFuturo { get; set; }

        public string SituacaoPagamento { get; set; } = "";     // "pago" ou "pendente" (vazio = isento/sem informação)
        public string VencimentoPagamento { get; set; } = "";   // yyyy-MM-dd
        public string PagoEm { get; set; } = "";                // yyyy-MM-dd

        public string Assinatura { get; set; } = "";

        public string Canonical()
        {
            var layouts = Layouts.Select(l => (l ?? "").Trim().ToUpperInvariant())
                                 .Where(l => l.Length > 0).Distinct().OrderBy(l => l, StringComparer.Ordinal);
            var texto = string.Join("\n", new[]
            {
            "GJS-LIC-v" + Versao,
            ClienteId.Trim(), Nome.Trim(), Cns_Cnpj.Trim(), CodigoIbge.Trim(),
            ResponsavelNome.Trim(), ResponsavelCargo.Trim(), ResponsavelEmail.Trim(),
            EmitidoEm.Trim(), Validade.Trim(),
            string.Join(",", layouts),
        });
            if (ValidoDe.Trim().Length > 0) texto += "\nDE:" + ValidoDe.Trim();
            if (Maquina.Trim().Length > 0) texto += "\nMAQ:" + Maquina.Trim().ToUpperInvariant();
            if (SolicitadoEm.Trim().Length > 0) texto += "\nSOL:" + SolicitadoEm.Trim();
            if (DiasContratados > 0) texto += "\nDIAS:" + DiasContratados;
            if (SolicitacaoId.Trim().Length > 0) texto += "\nSOLID:" + SolicitacaoId.Trim().ToUpperInvariant();
            if (ChaveId.Trim().Length > 0) texto += "\nKEY:" + ChaveId.Trim().ToUpperInvariant();
            if (PrestadoraNome.Trim().Length + PrestadoraCnpj.Trim().Length + PrestadoraResponsavel.Trim().Length > 0)
                texto += "\nPREST:" + PrestadoraNome.Trim() + "|" + PrestadoraCnpj.Trim() + "|" + PrestadoraResponsavel.Trim();
            return texto;
        }

        public static string KeyId(string publicKeyXml)
        {
            try
            {
                using var rsa = RSA.Create();
                rsa.FromXmlString(publicKeyXml);
                var p = rsa.ExportParameters(false);
                return Convert.ToHexString(SHA256.HashData(p.Modulus!.Concat(p.Exponent!).ToArray()))[..16];
            }
            catch (Exception) { return ""; }
        }

        public void Sign(string privateKeyXml)
        {
            using var rsa = RSA.Create();
            rsa.FromXmlString(privateKeyXml);
            var sig = rsa.SignData(Encoding.UTF8.GetBytes(Canonical()), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            Assinatura = Convert.ToBase64String(sig);
        }

        public bool Verify(string publicKeyXml)
        {
            if (string.IsNullOrWhiteSpace(Assinatura)) return false;
            try
            {
                using var rsa = RSA.Create();
                rsa.FromXmlString(publicKeyXml);
                return rsa.VerifyData(Encoding.UTF8.GetBytes(Canonical()), Convert.FromBase64String(Assinatura),
                                      HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch (Exception) { return false; }
        }

        public bool TemLayout(string? id) =>
            !string.IsNullOrWhiteSpace(id) && Layouts.Any(l => string.Equals(l?.Trim(), id.Trim(), StringComparison.OrdinalIgnoreCase));

        public DateTime? ValidoDeData() =>
            DateTime.TryParseExact(ValidoDe, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;

        public DateTime? ValidadeData() =>
            DateTime.TryParseExact(Validade, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;

        public int CalcularDiasContratados() =>
            ValidoDeData() is { } de && ValidadeData() is { } fim && fim >= de ? (fim.Date - de.Date).Days + 1 : 0;

        private const string Segredo = "6f8d2dab7b9bd1751e20fcf3e00c8d47030d5c45e4c82164";
        internal const string PrefixoArquivo = "GJSLIC1.";

        private static byte[] ChaveArquivo() => SHA256.HashData(Encoding.UTF8.GetBytes("GJS-LIC-FILE|" + Segredo));

        internal static string Cifrar(string json)
        {
            using var aes = Aes.Create();
            aes.Key = ChaveArquivo();
            aes.GenerateIV();
            var cifrado = aes.EncryptCbc(Encoding.UTF8.GetBytes(json), aes.IV);
            var b64 = Convert.ToBase64String(aes.IV.Concat(cifrado).ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return PrefixoArquivo + b64;
        }

        internal static string Decifrar(string texto)
        {
            try
            {
                var b64 = texto[PrefixoArquivo.Length..].Trim().Replace('-', '+').Replace('_', '/');
                b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
                var bytes = Convert.FromBase64String(b64);
                using var aes = Aes.Create();
                aes.Key = ChaveArquivo();
                return Encoding.UTF8.GetString(aes.DecryptCbc(bytes.AsSpan(16), bytes.AsSpan(0, 16)));
            }
            catch (Exception) { throw new InvalidDataException("Arquivo de licença corrompido ou de outra versão do aplicativo."); }
        }

        public static ClienteLicense Read(string path)
        {
            var texto = File.ReadAllText(path, Encoding.UTF8).Trim().TrimStart('\uFEFF');
            var json = texto.StartsWith(PrefixoArquivo, StringComparison.Ordinal) ? Decifrar(texto) : texto;
            try
            {
                return JsonHelper.DesserializarTela<ClienteLicense>(json)
                    ?? throw new InvalidDataException("Arquivo de licença vazio.");
            }
            catch (Newtonsoft.Json.JsonException)
            {
                throw new InvalidDataException("Arquivo de licença inválido.");
            }
        }

        public void Write(string path) =>
            File.WriteAllText(path, Cifrar(JsonHelper.SerializarTela(this)), new UTF8Encoding(false));
    }
}