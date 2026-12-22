using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Options;
using Respira.Patient.Application.Contracts.Security;
using Respira.Patient.Infrastructure.Security;

namespace Respira.Patient.Infrastructure.Data;

public sealed class PatientDbContextFactory : IDesignTimeDbContextFactory<PatientDbContext>
{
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


    public PatientDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseNpgsql("Host=localhost;Database=patient-db;")
            .Options;

        return new PatientDbContext(options, Create());
    }
}
