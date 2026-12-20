using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using System.IO;

namespace PeerUp.Data
{
    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {            
            var projectDir = Directory.GetCurrentDirectory();
            var localFile = Path.Combine(projectDir, "connection.local.txt");

            var connectionString = File.Exists(localFile)
                ? File.ReadAllText(localFile).Trim()
                : "Server=localhost;Database=PeerUpDb;Trusted_Connection=True;TrustServerCertificate=True";

            var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            optionsBuilder.UseSqlServer(connectionString);

            return new AppDbContext(optionsBuilder.Options);
        }
    }
}
