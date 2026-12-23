using Microsoft.EntityFrameworkCore;
using PeerUp.Models;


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
        public DbSet<TaskItem> Tasks { get; set; }

        // конструктор для работы с DI
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Настройка таблицы Users
            modelBuilder.Entity<User>(entity =>
            {
                // Уникальный email
                entity.HasIndex(u => u.Email).IsUnique();
                entity.HasIndex(u => u.Username).IsUnique();

                // дефолтные данные
                entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETDATE()");
                entity.Property(u => u.IsBlocked).HasDefaultValue(0);
                entity.Property(u => u.Role).HasDefaultValue(UserRole.Student);

                // огранчения
                entity.ToTable(t => t.HasCheckConstraint("CK_User_PasswordHashNotEmpty", "[PasswordHash] <> ''"));
            });

            // Настройка таблицы Profiles
            modelBuilder.Entity<Profile>(entity =>
            {
                // Связь User и Profile один ко одному
                entity.HasOne(p => p.User) // у профиля один пользователь
                      .WithOne(u => u.Profile) // у пользователя один профиль
                      .HasForeignKey<Profile>(p => p.UserId) // внешний ключ
                      .OnDelete(DeleteBehavior.Cascade); // при удалении одного удаляет другой

                // огранчения
                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Profile_FullNameNotEmpty", "[FullName] <> ''");
                    t.HasCheckConstraint("CK_Profile_UniversityNotEmpty", "[University] <> ''");
                });
            });

            // Настройка таблицы AvailabilitySlots
            modelBuilder.Entity<AvailabilitySlot>(entity =>
            {
                // связь с Profile
                entity.HasOne(s => s.Profile)
                      .WithMany(p => p.AvailabilitySlots)
                      .HasForeignKey(s => s.ProfileId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.ToTable(t =>
                {
                    // конец слота должен быть больше начала
                    t.HasCheckConstraint("CK_Slot_TimeOrder", "[EndHour] > [StartHour]");

                    // слот должен быть в пределе суток
                    t.HasCheckConstraint("CK_Slot_HoursValid", "[EndHour] <= 23 AND [StartHour] >= 0");
                });
            });

            // Настройка таблицы Subjects
            modelBuilder.Entity<Subject>(entity =>
            {
                // уникальное название предмета
                entity.HasIndex(s => s.Name).IsUnique();

                entity.ToTable(t =>
                {
                    // ограничения
                    t.HasCheckConstraint("CK_Subject_NameNotEmpty", "[Name] <> ''");
                    t.HasCheckConstraint("CK_Subject_CategoryNotEmpty", "[Category] <> ''");
                });
            });

            // Настройка таблицы StudyGoals
            modelBuilder.Entity<StudyGoal>(entity =>
            {
                entity.HasIndex(g => g.Title);

                // ограничения
                entity.ToTable(t => t.HasCheckConstraint("CK_StudyGoal_TitleNotEmpty", "[Title] <> ''"));
            });

            // Настройка таблицы ProfileSubjects
            modelBuilder.Entity<ProfileSubject>(entity =>
            {
                // связь с Profile
                entity.HasOne(ps => ps.Profile)
                      .WithMany(ps => ps.ProfileSubjects)
                      .HasForeignKey(ps => ps.ProfileId)
                      .OnDelete(DeleteBehavior.Cascade);

                // связь с Subject
                entity.HasOne(ps => ps.Subject)
                      .WithMany(ps => ps.ProfileSubjects)
                      .HasForeignKey(ps => ps.SubjectId)
                      .OnDelete(DeleteBehavior.Restrict);

                // связь с StudyGoal
                entity.HasOne(ps => ps.StudyGoal)
                      .WithMany(ps => ps.ProfileSubjects)
                      .HasForeignKey(ps => ps.GoalId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t => t.HasCheckConstraint("CK_PS_LevelRange", "[Level] >= 1 AND [Level] <= 5"));

                entity.HasIndex(ps => new { ps.ProfileId, ps.SubjectId, ps.GoalId }).IsUnique();
            });

            // Настройка таблицы BuddyRequests
            modelBuilder.Entity<BuddyRequest>(entity =>
            {
                // Явная связь с Sender (Отправитель)
                entity.HasOne(br => br.Sender)
                      .WithMany() // Если у User нет навигационного свойства SentRequests, оставь ManyWith()
                      .HasForeignKey(br => br.SenderId)
                      .OnDelete(DeleteBehavior.Restrict); // При удалении отправителя удаляем заявку

                // Явная связь с Receiver (Получатель)
                entity.HasOne(br => br.Receiver)
                      .WithMany() // Аналогично, если нет ReceivedRequests
                      .HasForeignKey(br => br.ReceiverId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(r => r.SenderId);
                entity.HasIndex(r => r.ReceiverId);

                // дефолтные значения
                entity.Property(r => r.Status).HasDefaultValue(RequestStatus.Pending);
                entity.Property(r => r.CreatedAt).HasDefaultValueSql("GETDATE()");

                entity.ToTable("BuddyRequests", tb => tb.HasTrigger("trg_BuddyRequests_StatusAudit"));
            });

            // Настройка таблицы ChatMessages
            modelBuilder.Entity<ChatMessage>(entity =>
            {
                // связь с Request
                entity.HasOne(m => m.Request)
                      .WithMany(m => m.ChatMessages)
                      .HasForeignKey(m => m.RequestId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.Property(m => m.SendAt).HasDefaultValueSql("GETDATE()");

                entity.ToTable(t => t.HasCheckConstraint("CK_ChatMessages_ContentNotEmpty", "[Content] <> ''"));
            });

            // Настройка таблицы Complaints
            modelBuilder.Entity<Complaint>(entity =>
            {
                entity.HasIndex(c => c.ReporterId);
                entity.HasIndex(c => c.ReportedUserId);

                entity.Property(c => c.Status).HasDefaultValue(ComplaintStatus.Pending);
                entity.Property(c => c.CreatedAt).HasDefaultValueSql("GETDATE()");

                entity.ToTable(t => t.HasCheckConstraint("CK_Complaints_ReasonNotEmpty", "[Reason] <> ''"));

                entity.HasOne(c => c.Reporter)
                    .WithMany()
                    .HasForeignKey(c => c.ReporterId)
                    .OnDelete(DeleteBehavior.Restrict); // ← Не удалять жалобы при удалении репортера

                entity.HasOne(c => c.ReportedUser)
                    .WithMany()
                    .HasForeignKey(c => c.ReportedUserId)
                    .OnDelete(DeleteBehavior.Restrict); // ← Не удалять жалобы при удалении нарушителя

                entity.HasOne(c => c.Moderator)
                    .WithMany()
                    .HasForeignKey(c => c.ModeratorId)
                    .IsRequired(false) // ← ModeratorId nullable, поэтому IsRequired = false
                    .OnDelete(DeleteBehavior.SetNull); // ← При удалении модератора обнулить поле, но сохранить жалобу

                entity.Property(c => c.ModeratorComment).HasMaxLength(500);

                // Индекс для быстрого поиска жалоб по статусу (для фильтрации в UI)
                entity.HasIndex(c => c.Status);

                // Составной индекс: кто жалуется на кого + статус (ускоряет проверку дублей в SubmitComplaintAsync)
                entity.HasIndex(c => new { c.ReporterId, c.ReportedUserId, c.Status });

                // Проверка: нельзя подать жалобу на самого себя (дублирование логики сервиса на уровне БД)
                entity.ToTable(t => t.HasCheckConstraint("CK_Complaints_NotSelfReport", "[ReporterId] <> [ReportedUserId]"));
            });

            modelBuilder.Entity<TaskItem>(entity =>
            {
                entity.HasIndex(t => t.RequestId);

                entity.HasOne(t => t.Request)
                      .WithMany() 
                      .HasForeignKey(t => t.RequestId)
                      .OnDelete(DeleteBehavior.Cascade); 

                entity.HasOne(t => t.CreatorUser)
                      .WithMany()
                      .HasForeignKey(t => t.CreatorUserId)
                      .OnDelete(DeleteBehavior.Restrict); 

                entity.ToTable(t => t.HasCheckConstraint("CK_Task_TitleNotEmpty", "[Title] <> ''"));

                entity.Property(t => t.CreatedAt).HasDefaultValueSql("GETDATE()");
            });
        }
    }
}