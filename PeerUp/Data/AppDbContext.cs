using Microsoft.EntityFrameworkCore;
using PeerUp.Models;

/*
namespace PeerUp.Data
{
    // контекст базы данных
    public class AppDbContext : DbContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<StudyGoal> StudyGoals { get; set; }
        public DbSet<ProfileSubject> ProfileSubjects { get; set; }
        public DbSet<Profile> Profiles { get; set; }
        public DbSet<Complaint> Complaints { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }
        public DbSet<BuddyRequest> BuddyRequests { get; set; }
        public DbSet<AvailabilitySlot> AvailabilitySlots { get; set; }

        // конструктор для работы с DI
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Настройка таблицы User
            modelBuilder.Entity<User>(entity =>
            {
                // Уникальный email
                entity.HasIndex(u => u.Email).IsUnique();

                // дефолтные данные
                entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETDATE()");
                entity.Property(u => u.IsBlocked).HasDefaultValue(0);
                entity.Property(u => u.Role).HasDefaultValue(UserRole.Student);

                // огранчения
                entity.ToTable(t => t.HasCheckConstraint("CK_User_PasswordHashNotEmpty", "[PasswordHash] <> ''"));
            });

            // Настройка таблицы Profile
            modelBuilder.Entity<Profile>(entity => 
            {
                // Связь User и Profile один ко одному
                entity.HasOne(p => p.User) // у профиля один пользователь
                      .WithOne(u => u.Profile) // у пользователя один профиль
                      .HasForeignKey<Profile>(p => p.UserId) // внешний ключ
                      .OnDelete(DeleteBehavior.Cascade); // при удалении одного удаляет другой

                // огранчения
                entity.ToTable(t => t.HasCheckConstraint("CK_Profile_FullNameNotEmpty", "[FullName] <> ''"));
                entity.ToTable(t => t.HasCheckConstraint("CK_Profile_UniversityNotEmpty", "[University] <> ''"));
            });

            // Настройка таблицы AvailabilitySlot
            modelBuilder.Entity<AvailabilitySlot>(entity => 
            {
                // связь с Profile
                entity.HasOne(s => s.Profile)
                      .WithMany(p => p.AvailabilitySlots)
                      .HasForeignKey(s => s.ProfileId)
                      .OnDelete(DeleteBehavior.Cascade);

                // конец слота должен быть больше начала
                entity.ToTable(t => t.HasCheckConstraint("CK_Slot_TimeOrder", "[EndHour] > [StartHour]"));

                // слот должен быть в пределе суток
                entity.ToTable(t => t.HasCheckConstraint("CK_Slot_HoursValid", "[EndHour] <= 23 AND [StartHour] >= 0"));
            });

            modelBuilder.Entity<Subject>(entity => 
            {
                // уникальное название предмета
                entity.HasIndex(s => s.Name).IsUnique();

                // ограничения
                entity.ToTable(t => t.HasCheckConstraint("CK_Profile_NameNotEmpty", "[Name] <> ''"));
                entity.ToTable(t => t.HasCheckConstraint("CK_Profile_CategoryNotEmpty", "[Category] <> ''"));
            });
        }
    }
}
*/