using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;
using System.IO;

namespace PeerUp.ViewModels;

public partial class ProfileViewModel : ViewModelBase
{
    private readonly IProfileService _profileService;

    private int _profileId;
    private int _userId;

    private byte[]? _pendingAvatarBytes;
    private string? _pendingAvatarFileName;

    [ObservableProperty]
    private string? _avatarPath;

    public event Action<string?>? AvatarChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScreenTitle))]
    [NotifyPropertyChangedFor(nameof(SaveButtonText))]
    private bool _isOnboardingMode;

    [ObservableProperty]
    private string _fullName = string.Empty;

    [ObservableProperty]
    private string _university = string.Empty;

    [ObservableProperty]
    private string _bio = string.Empty;

    [ObservableProperty]
    private int _timeZoneOffset = 9;

    // Поля для добавления нового предмета и цели обучения
    [ObservableProperty]
    private Subject? _selectedSubject;

    [ObservableProperty]
    private StudyGoal? _selectedStudyGoal;

    [ObservableProperty]
    private int _selectedLevel = 1;

    // Поля для добавления нового свободного слота времени
    [ObservableProperty]
    private byte _selectedDayOfWeek = 1;

    [ObservableProperty]
    private byte _startHour = 18;

    [ObservableProperty]
    private byte _endHour = 20;

    // Статусы, ошибки и индикатор загрузки
    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasFullNameError;

    [ObservableProperty]
    private bool _hasUniversityError;

    [ObservableProperty]
    private bool _isBusy;

    public event Action<Profile>? ProfileSaved;

    public ProfileViewModel(IProfileService profileService)
    {
        _profileService = profileService;
    }

    public string ScreenTitle => IsOnboardingMode
        ? "Настройка профиля студента"
        : "Мой профиль";

    public string SaveButtonText => IsOnboardingMode
        ? "Завершить и перейти к поиску"
        : "Сохранить изменения";

    public ObservableCollection<ProfileSubject> ProfileSubjects { get; } = [];
    public ObservableCollection<AvailabilitySlot> AvailabilitySlots { get; } = [];

    public ObservableCollection<Subject> AvailableSubjects { get; } = [];
    public ObservableCollection<StudyGoal> AvailableGoals { get; } = [];

    partial void OnFullNameChanged(string value) => HasFullNameError = false;

    partial void OnUniversityChanged(string value) => HasUniversityError = false;

    public async Task LoadProfileAsync(int userId, bool isOnboarding = false)
    {
        _userId = userId;
        IsOnboardingMode = isOnboarding;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        _pendingAvatarBytes = null;
        _pendingAvatarFileName = null;
        AvatarPath = null;

        try
        {
            IsBusy = true;

            var subjects = await _profileService.GetSubjectAsync();
            AvailableSubjects.Clear();
            foreach (var subject in subjects)
            {
                AvailableSubjects.Add(subject);
            }

            var goals = await _profileService.GetStudyGoalAsync();
            AvailableGoals.Clear();
            foreach (var goal in goals)
            {
                AvailableGoals.Add(goal);
            }

            Profile? profile = await _profileService.GetProfileAsync(userId);
            if (profile == null)
            {
                _profileId = 0;
                return;
            }

            _profileId = profile.Id;
            FullName = profile.FullName;
            University = profile.University;
            Bio = profile.Bio ?? string.Empty;
            TimeZoneOffset = profile.TimeZoneOffset;
            AvatarPath = profile.AvatarPath;

            ProfileSubjects.Clear();
            foreach (var subject in profile.ProfileSubjects)
            {
                ProfileSubjects.Add(subject);
            }

            AvailabilitySlots.Clear();
            foreach (var slot in profile.AvailabilitySlots)
            {
                AvailabilitySlots.Add(slot);
            }
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось подключиться к базе данных. Проверьте соединение и повторите попытку.";
        }
        finally
        {
            IsBusy = false;
        }
    }
    public async Task<bool> UploadAvatarAsync(byte[] imageBytes, string originalFileName)
    {
        if (imageBytes == null || imageBytes.Length == 0)
            return false;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        if (_profileId == 0)
        {
            _pendingAvatarBytes = imageBytes;
            _pendingAvatarFileName = originalFileName;
            StatusMessage = "Фото выбрано — сохранится вместе с профилем.";
            return true;
        }

        try
        {
            IsBusy = true;
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Avatars"));

            using var ms = new MemoryStream(imageBytes);
            bool ok = await _profileService.UpdateAvatarAsync(_userId, ms, originalFileName);
            if (!ok)
            {
                ErrorMessage = "Не удалось сохранить аватарку.";
                return false;
            }

            var refreshed = await _profileService.GetProfileAsync(_userId);
            AvatarPath = refreshed?.AvatarPath;
            AvatarChanged?.Invoke(AvatarPath);
            StatusMessage = "Аватарка обновлена.";
            return true;
        }
        catch (Exception)
        {
            ErrorMessage = "Ошибка при сохранении аватарки.";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void AddSubject()
    {
        ErrorMessage = string.Empty;

        if (SelectedSubject == null || SelectedStudyGoal == null)
        {
            ErrorMessage = "Выберите предмет и цель обучения.";
            return;
        }

        bool alreadyExists = ProfileSubjects.Any(ps =>
            ps.SubjectId == SelectedSubject.Id && ps.GoalId == SelectedStudyGoal.Id);

        if (alreadyExists)
        {
            ErrorMessage = "Эта дисциплина с выбранной целью уже добавлена.";
            return;
        }

        ProfileSubjects.Add(new ProfileSubject
        {
            ProfileId = _profileId,
            SubjectId = SelectedSubject.Id,
            GoalId = SelectedStudyGoal.Id,
            Level = SelectedLevel,
            Subject = SelectedSubject,
            StudyGoal = SelectedStudyGoal
        });
    }

    [RelayCommand]
    private void RemoveSubject(ProfileSubject? item)
    {
        if (item != null)
        {
            ProfileSubjects.Remove(item);
        }
    }

    [RelayCommand]
    private void AddSlot()
    {
        ErrorMessage = string.Empty;

        if (StartHour >= EndHour || EndHour > 23)
        {
            ErrorMessage = "Время окончания должно быть больше времени начала и не превышать 23:00.";
            return;
        }

        bool hasOverlap = AvailabilitySlots.Any(s =>
            s.DayOfWeek == SelectedDayOfWeek &&
            StartHour < s.EndHour &&
            EndHour > s.StartHour);

        if (hasOverlap)
        {
            ErrorMessage = "Этот временной слот пересекается с уже добавленным.";
            return;
        }

        AvailabilitySlots.Add(new AvailabilitySlot
        {
            ProfileId = _profileId,
            DayOfWeek = SelectedDayOfWeek,
            StartHour = StartHour,
            EndHour = EndHour
        });
    }

    [RelayCommand]
    private void RemoveSlot(AvailabilitySlot? slot)
    {
        if (slot != null)
        {
            AvailabilitySlots.Remove(slot);
        }
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        HasFullNameError = false;
        HasUniversityError = false;

        if (string.IsNullOrWhiteSpace(FullName))
        {
            HasFullNameError = true;
            ErrorMessage = "Укажите отображаемое имя.";
            return;
        }

        if (string.IsNullOrWhiteSpace(University))
        {
            HasUniversityError = true;
            ErrorMessage = "Укажите учебное заведение.";
            return;
        }

        try
        {
            IsBusy = true;

            var profile = new Profile
            {
                Id = _profileId,
                UserId = _userId,
                FullName = FullName.Trim(),
                University = University.Trim(),
                Bio = string.IsNullOrWhiteSpace(Bio) ? null : Bio.Trim(),
                TimeZoneOffset = TimeZoneOffset,
                ProfileSubjects = ProfileSubjects.ToList(),
                AvatarPath = AvatarPath,
                AvailabilitySlots = AvailabilitySlots.ToList()

            };
            await _profileService.SaveProfileAsync(profile);
            if (_profileId == 0)
                _profileId = profile.Id;

            if (_pendingAvatarBytes != null && !string.IsNullOrWhiteSpace(_pendingAvatarFileName))
            {
                Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Avatars"));
                using var ms = new MemoryStream(_pendingAvatarBytes);
                if (await _profileService.UpdateAvatarAsync(_userId, ms, _pendingAvatarFileName))
                {
                    var refreshed = await _profileService.GetProfileAsync(_userId);
                    AvatarPath = refreshed?.AvatarPath;
                    profile.AvatarPath = AvatarPath;
                    AvatarChanged?.Invoke(AvatarPath);
                }

                _pendingAvatarBytes = null;
                _pendingAvatarFileName = null;
            }
            StatusMessage = "Профиль успешно сохранён.";
            ProfileSaved?.Invoke(profile);
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось подключиться к базе данных. Проверьте соединение и повторите попытку.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
