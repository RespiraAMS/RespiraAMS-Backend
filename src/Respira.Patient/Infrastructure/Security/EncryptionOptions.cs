namespace Respira.Patient.Infrastructure.Security
{
    public class EncryptionOptions
    {
        public const string SectionName = "EncryptionConfig";

        public byte Version { get; set; } = 1;
        public int KeySize { get; set; } = 32;
        public int HeaderSize { get; set; } = 2;
        public int NonceSize { get; set; } = 12;
        public int TagSize { get; set; } = 16;
        public Dictionary<byte, byte[]> Keys { get; set; } = [];
        public byte ActiveKeyId { get; set; }
    }
}
