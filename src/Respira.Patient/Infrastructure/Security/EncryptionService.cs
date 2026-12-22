using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Respira.Patient.Application.Contracts.Security;

namespace Respira.Patient.Infrastructure.Security
{
    public sealed class AesGcmEncryptionService(IOptions<EncryptionOptions> options) : IEncryptionService, IDisposable
    {
        private readonly int Overhead = options.Value.HeaderSize + options.Value.NonceSize + options.Value.TagSize;

        private readonly Dictionary<byte, byte[]> _keys = [];
        private readonly byte _activeKeyId;
        private bool _disposed;

        public AesGcmEncryptionService(byte activeKeyId, IOptions<EncryptionOptions> options) : this(options)
        {
            var keys = options.Value.Keys;
            ArgumentNullException.ThrowIfNull(keys);

            foreach (var (id, key) in keys)
            {
                if (key is null || key.Length != options.Value.KeySize)
                {
                    throw new ArgumentException($"Key {id} must be {options.Value.KeySize} bytes.", nameof(keys));
                }

                _keys[id] = (byte[])key.Clone();
            }

            if (!_keys.ContainsKey(activeKeyId))
            {
                throw new ArgumentException("The active key id is not in the key set.", nameof(activeKeyId));
            }

            _activeKeyId = activeKeyId;
        }

        public byte[] GenerateKey() => RandomNumberGenerator.GetBytes(options.Value.KeySize);

        public byte[] Encrypt(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var payload = new byte[Overhead + plaintext.Length];
            payload[0] = options.Value.Version;
            payload[1] = _activeKeyId;

            var nonce = payload.AsSpan(options.Value.HeaderSize, options.Value.NonceSize);
            var tag = payload.AsSpan(options.Value.HeaderSize + options.Value.NonceSize, options.Value.TagSize);
            var ciphertext = payload.AsSpan(Overhead);

            // A nonce must never repeat for the same key. With random nonces,
            // rotate the key well before 2^32 encryptions.
            RandomNumberGenerator.Fill(nonce);

            using var aes = new AesGcm(_keys[_activeKeyId], options.Value.TagSize);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, BuildAad(payload.AsSpan(0, options.Value.HeaderSize), associatedData));

            return payload;
        }

        public byte[] Decrypt(ReadOnlySpan<byte> payload, ReadOnlySpan<byte> associatedData = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (payload.Length < Overhead || payload[0] != options.Value.Version)
            {
                throw new CryptographicException("Invalid or unsupported payload.");
            }

            if (!_keys.TryGetValue(payload[1], out var key))
            {
                throw new CryptographicException("Unknown key id.");
            }

            var nonce = payload.Slice(options.Value.HeaderSize, options.Value.NonceSize);
            var tag = payload.Slice(options.Value.HeaderSize + options.Value.NonceSize, options.Value.TagSize);
            var ciphertext = payload[Overhead..];
            var plaintext = new byte[ciphertext.Length];

            // Throws if the data, header or associated data was altered.
            using var aes = new AesGcm(key, options.Value.TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, BuildAad(payload[..options.Value.HeaderSize], associatedData));

            return plaintext;
        }

        public string EncryptString(string plaintext, string? context = null)
        {
            ArgumentNullException.ThrowIfNull(plaintext);

            var bytes = Encoding.UTF8.GetBytes(plaintext);
            try
            {
                return Convert.ToBase64String(Encrypt(bytes, Encoding.UTF8.GetBytes(context ?? "")));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }

        public string DecryptString(string payload, string? context = null)
        {
            ArgumentNullException.ThrowIfNull(payload);

            byte[] data;
            try
            {
                data = Convert.FromBase64String(payload);
            }
            catch (FormatException ex)
            {
                throw new CryptographicException("Payload is not valid Base64.", ex);
            }

            var bytes = Decrypt(data, Encoding.UTF8.GetBytes(context ?? ""));
            try
            {
                return Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            foreach (var key in _keys.Values)
                CryptographicOperations.ZeroMemory(key);

            _disposed = true;
        }

        private static byte[] BuildAad(ReadOnlySpan<byte> header, ReadOnlySpan<byte> associatedData)
        {
            var aad = new byte[header.Length + associatedData.Length];
            header.CopyTo(aad);
            associatedData.CopyTo(aad.AsSpan(header.Length));
            return aad;
        }
    }
}
