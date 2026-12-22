namespace Respira.Patient.Application.Contracts.Security
{
    public interface IEncryptionService
    {
        byte[] Encrypt(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData = default);
        byte[] Decrypt(ReadOnlySpan<byte> payload, ReadOnlySpan<byte> associatedData = default);
        string EncryptString(string plaintext, string? context = null);
        string DecryptString(string payload, string? context = null);
    }
}
