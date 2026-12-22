using Microsoft.Extensions.Options;
using Respira.Patient.Application.Contracts.Security;
using Respira.Patient.Infrastructure.Security;

namespace Respira.Patient.Application.Test
{
    internal static class TestEncryption
    {
        public static readonly IEncryptionService Service = Create();

        private static IEncryptionService Create()
        {
            var options = Options.Create(new EncryptionOptions
            {
                Keys = new Dictionary<byte, byte[]>
                {
                    [1] = [.. Enumerable.Repeat((byte)7, 32)]
                },
                ActiveKeyId = 1
            });

            return new AesGcmEncryptionService(activeKeyId: 1, options);
        }
    }
}
