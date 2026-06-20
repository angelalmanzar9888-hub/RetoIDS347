using System.Text;
using System.Text.Json;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace QuantumLicense.Api.Licensing;

public sealed class CryptoManager
{
    public const string DefaultAlgorithm = "ML-DSA-65";

    public KeyPairDto GenerateKeys(string algorithm = DefaultAlgorithm)
    {
        var parameters = ResolveParameters(algorithm);
        var generator = new MLDsaKeyPairGenerator();
        generator.Init(new MLDsaKeyGenerationParameters(new SecureRandom(), parameters));
        var keyPair = generator.GenerateKeyPair();
        var publicKey = (MLDsaPublicKeyParameters)keyPair.Public;
        var privateKey = (MLDsaPrivateKeyParameters)keyPair.Private;

        return new KeyPairDto(
            parameters.Name,
            Base64Url.Encode(publicKey.GetEncoded()),
            Base64Url.Encode(privateKey.GetEncoded()));
    }

    public string SignPayload(JsonElement payload, string privateKeyBase64Url, string algorithm = DefaultAlgorithm)
    {
        var parameters = ResolveParameters(algorithm);
        var privateKey = MLDsaPrivateKeyParameters.FromEncoding(parameters, Base64Url.Decode(privateKeyBase64Url));
        var message = Encoding.UTF8.GetBytes(CanonicalJson.Serialize(payload));
        var signer = new MLDsaSigner(parameters, false);
        signer.Init(true, privateKey);
        signer.BlockUpdate(message, 0, message.Length);
        return Base64Url.Encode(signer.GenerateSignature());
    }

    public bool VerifyPayload(JsonElement payload, string signatureBase64Url, string publicKeyBase64Url, string algorithm = DefaultAlgorithm)
    {
        try
        {
            var parameters = ResolveParameters(algorithm);
            var publicKey = MLDsaPublicKeyParameters.FromEncoding(parameters, Base64Url.Decode(publicKeyBase64Url));
            var signature = Base64Url.Decode(signatureBase64Url);
            var message = Encoding.UTF8.GetBytes(CanonicalJson.Serialize(payload));
            var verifier = new MLDsaSigner(parameters, false);
            verifier.Init(false, publicKey);
            verifier.BlockUpdate(message, 0, message.Length);
            return verifier.VerifySignature(signature);
        }
        catch
        {
            return false;
        }
    }

    private static MLDsaParameters ResolveParameters(string algorithm)
    {
        return algorithm.Trim().ToUpperInvariant() switch
        {
            "ML-DSA-44" or "ML_DSA_44" => MLDsaParameters.ml_dsa_44,
            "ML-DSA-87" or "ML_DSA_87" => MLDsaParameters.ml_dsa_87,
            _ => MLDsaParameters.ml_dsa_65
        };
    }
}

public sealed record KeyPairDto(string Algorithm, string PublicKey, string PrivateKey);

public static class Base64Url
{
    public static string Encode(byte[] data)
    {
        return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static byte[] Decode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + ((4 - padded.Length % 4) % 4), '=');
        return Convert.FromBase64String(padded);
    }
}

public static class CanonicalJson
{
    public static string Serialize(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            WriteElement(writer, element);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteElement(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteElement(writer, item);
                }
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText());
                break;
            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                writer.WriteNullValue();
                break;
        }
    }
}
