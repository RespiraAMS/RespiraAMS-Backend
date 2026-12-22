using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Respira.Patient.Application.Contracts.Security;

namespace Respira.Patient.Infrastructure.Util.Database
{
    public class PiiConverter(IEncryptionService encryption, string context)
        : ValueConverter<string, string>(
            plaintext => encryption.EncryptString(plaintext, context),
            ciphertext => encryption.DecryptString(ciphertext, context))
    {
    }

    public static class EncryptionPropertyBuilderExtensions
    {
        public static PropertyBuilder<string> IsEncrypted(
            this PropertyBuilder<string> property,
            IEncryptionService encryption,
            string context)
        {
            return property.HasConversion(new PiiConverter(encryption, context));
        }
    }
}
