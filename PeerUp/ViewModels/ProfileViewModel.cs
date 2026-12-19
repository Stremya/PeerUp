using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class ProfileViewModel : ViewModelBase
{
    private readonly IProfileService _profileService;

    private int _profileId;
    private int _userId;
    private bool _isOnboardingMode;
    private string _fullName = string.Empty;
    private string _university = string.Empty;
    private string _bio = string.Empty;
    private int _timeZoneOffset = 9;

    // Поля для добавления нового предмета и цели обучения
    private Subject? _selectedSubject;
    private StudyGoal? _selectedStudyGoal;
    private int _selectedLevel = 1;

    // Поля для добавления нового свободного слота времени
    private byte _selectedDayOfWeek = 1;
    private byte _startHour = 18;
    private byte _endHour = 20;

    // Статусы, ошибки и индикатор загрузки
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _hasFullNameError;
    private bool _hasUniversityError;
    private bool _isBusy;

    // Событие после успешного сохранения анкеты
    public event Action<Profile>? ProfileSaved;

    public ProfileViewModel(IProfileService profileService)
    {
        _profileService = profileService;
    }

    // Флаг режима первичного заполнения после регистрации (true = мастер, false = редактирование)
    public bool IsOnboardingMode
    {
        get => _isOnboardingMode;
        set
        {
            if (SetProperty(ref _isOnboardingMode, value))
            {
                OnPropertyChanged(nameof(ScreenTitle));
                OnPropertyChanged(nameof(SaveButtonText));
            }
        }
    }

    // Динамические подписи для UI в зависимости от режима
    public string ScreenTitle => IsOnboardingMode
        ? "Настройка профиля студента"
        : "Мой профиль";

    public string SaveButtonText => IsOnboardingMode
        ? "Завершить и перейти к поиску"
        : "Сохранить изменения";

    // Основные поля анкеты
    public string FullName
    {
        get => _fullName;
        set
        {
            if (SetProperty(ref _fullName, value))
                HasFullNameError = false;
        }
    }

    public string University
    {
        get => _university;
        set
        {
            if (SetProperty(ref _university, value))
                HasUniversityError = false;
        }
    }

    public string Bio
    {
        get => _bio;
        set => SetProperty(ref _bio, value);
    }

    public int TimeZoneOffset
    {
        get => _timeZoneOffset;
        set => SetProperty(ref _timeZoneOffset, value);
    }

    // Коллекции выбранных дисциплин и свободных временных слотов студента
    public ObservableCollection<ProfileSubject> ProfileSubjects { get; } = new();
    public ObservableCollection<AvailabilitySlot> AvailabilitySlots { get; } = new();

    // Справочники доступных предметов и целей (загружаются из IProfileService)
    public ObservableCollection<Subject> AvailableSubjects { get; } = new();
    public ObservableCollection<StudyGoal> AvailableGoals { get; } = new();

    // Свойства для формы добавления новой дисциплины
    public Subject? SelectedSubject
    {
        get => _selectedSubject;
        set => SetProperty(ref _selectedSubject, value);
    }

    public StudyGoal? SelectedStudyGoal
    {
        get => _selectedStudyGoal;
        set => SetProperty(ref _selectedStudyGoal, value);
    }

    public int SelectedLevel
    {
        get => _selectedLevel;
        set => SetProperty(ref _selectedLevel, value);
    }

    // Свойства для формы добавления свободного слота
    public byte SelectedDayOfWeek
    {
        get => _selectedDayOfWeek;
        set => SetProperty(ref _selectedDayOfWeek, value);
    }

    public byte StartHour
    {
        get => _startHour;
        set => SetProperty(ref _startHour, value);
    }

    public byte EndHour
    {
        get => _endHour;
        set => SetProperty(ref _endHour, value);
    }

    // Сообщения об ошибках, статусе и флаги валидации UI
    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool HasFullNameError
    {
        get => _hasFullNameError;
        set => SetProperty(ref _hasFullNameError, value);
    }

    public bool HasUniversityError
    {
        get => _hasUniversityError;
        set => SetProperty(ref _hasUniversityError, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    // Загрузка справочников и существующего профиля пользователя по его UserId
    public async Task LoadProfileAsync(int userId, bool isOnboarding = false)
    {
        _userId = userId;
        IsOnboardingMode = isOnboarding;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;

            // 1. Загружаем справочники предметов и целей для выпадающих списков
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

            // 2. Загружаем сам профиль пользователя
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

    // Команда добавления изучаемой дисциплины и цели обучения
    [RelayCommand]
    private void AddSubject()
    {
        ErrorMessage = string.Empty;

        if (SelectedSubject == null || SelectedStudyGoal == null)
        {
            ErrorMessage = "Выберите предмет и цель обучения.";
            return;
        }

        // Проверяем, чтобы один и тот же предмет с той же целью не дублировался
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

    // Команда удаления дисциплины из списка
    [RelayCommand]
    private void RemoveSubject(ProfileSubject? item)
    {
        if (item != null)
        {
            ProfileSubjects.Remove(item);
        }
    }

    // Команда добавления свободного временного слота
    [RelayCommand]
    private void AddSlot()
    {
        ErrorMessage = string.Empty;

        if (StartHour >= EndHour || EndHour > 24)
        {
            ErrorMessage = "Время окончания должно быть больше времени начала.";
            return;
        }

        // Проверка на пересечение с уже добавленными слотами в этот же день недели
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

    // Команда удаления временного слота
    [RelayCommand]
    private void RemoveSlot(AvailabilitySlot? slot)
    {
        if (slot != null)
        {
            AvailabilitySlots.Remove(slot);
        }
    }

    // Команда сохранения профиля через интерфейс IProfileService
    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (IsBusy) return;

        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
        HasFullNameError = false;
        HasUniversityError = false;

        // Проверка обязательных полей анкеты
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
                AvailabilitySlots = AvailabilitySlots.ToList()
            };
            await _profileService.SaveProfileAsync(profile);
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