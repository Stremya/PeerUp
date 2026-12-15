<div align="center">

<!-- Декоративная шапка в стиле Academic Dark Glass & Neon Focus -->
<img src="https://capsule-render.vercel.app/api?type=waving&color=0:0F172A,50:6366F1,100:10B981&height=180&section=header&text=PeerUP%20%C2%B7%20Traceability%20Matrix&fontSize=36&fontColor=F8FAFC&fontAlignY=38&desc=%D0%9C%D0%B0%D1%82%D1%80%D0%B8%D1%86%D0%B0%20%D1%82%D1%80%D0%B0%D1%81%D1%81%D0%B8%D1%80%D0%BE%D0%B2%D0%BA%D0%B8%20%D1%82%D1%80%D0%B5%D0%B1%D0%BE%D0%B2%D0%B0%D0%BD%D0%B8%D0%B9%20(RTM)%20%E2%80%94%20%D0%90%D0%98%D0%A1%20%C2%ABPeerUP%C2%BB&descSize=16&descAlignY=62" width="100%" alt="PeerUP Header"/>

<p>
  <img src="https://img.shields.io/badge/Документ-АИС.PEERUP.RTM--01-6366F1?style=for-the-badge" alt="Doc ID"/>
  <img src="https://img.shields.io/badge/Этап-ЧП2_(v1.3)-8B5CF6?style=for-the-badge" alt="Checkpoint"/>
  <img src="https://img.shields.io/badge/Релиз-MVP_v1.0-10B981?style=for-the-badge" alt="Release"/>
  <img src="https://img.shields.io/badge/Покрытие_ТЗ-100%25-059669?style=for-the-badge" alt="Coverage"/>
</p>

<p>
  <img src="https://img.shields.io/badge/.NET_10-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10"/>
  <img src="https://img.shields.io/badge/C%23_14-239120?style=flat-square&logo=csharp&logoColor=white" alt="C#"/>
  <img src="https://img.shields.io/badge/Avalonia_UI-8B44AC?style=flat-square" alt="Avalonia UI"/>
  <img src="https://img.shields.io/badge/EF_Core-512BD4?style=flat-square" alt="EF Core"/>
  <img src="https://img.shields.io/badge/MS_SQL_Server-CC2927?style=flat-square&logo=microsoftsqlserver&logoColor=white" alt="SQL Server"/>
  <img src="https://img.shields.io/badge/ГОСТ_34.602--89_%7C_19.301--79-1E293B?style=flat-square" alt="GOST"/>
</p>

</div>

---

## 📋 Паспорт документа

<table>
  <tr>
    <th align="left" width="240">🔖 Атрибут</th>
    <th align="left">Описание и реквизиты</th>
  </tr>
  <tr>
    <td><strong>Проект</strong></td>
    <td>Автоматизированная информационная система подбора учебных напарников «PeerUP» (<code>АИС «PeerUP»</code>)</td>
  </tr>
  <tr>
    <td><strong>Шифр темы</strong></td>
    <td><code>РПО-ХАКАТОН-2026-PEERUP</code></td>
  </tr>
  <tr>
    <td><strong>Источник требований</strong></td>
    <td>Техническое задание <code>АИС.PEERUP.ТЗ-01</code> (версия <code>tz-v1.0</code>, ГОСТ 34.602-89)</td>
  </tr>
  <tr>
    <td><strong>Владелец продукта</strong></td>
    <td>Роман Филиппов (Product Owner)</td>
  </tr>
  <tr>
    <td><strong>Команда разработки</strong></td>
    <td>А. Будаев (Scrum Master) · И. Новиков (Tech Lead) · Д. Нагаев (UI/UX Designer)</td>
  </tr>
  <tr>
    <td><strong>Расположение в Git</strong></td>
    <td><code>/docs/traceability.md</code></td>
  </tr>
</table>

---

## 🧭 Быстрая навигация

<table>
  <tr>
    <td align="center" width="33%">
      <strong><a href="#1-визуальная-карта-трассировки">1. Карта связей</a></strong><br/>
      <sub>Диаграмма сквозной архитектуры от ТЗ до тестов</sub>
    </td>
    <td align="center" width="33%">
      <strong><a href="#2-сводный-дашборд-покрытия">2. Дашборд покрытия</a></strong><br/>
      <sub>Метрики готовности и сводка по категориям</sub>
    </td>
    <td align="center" width="33%">
      <strong><a href="#3-функциональные-требования-f-01--f-10">3. Функции MVP</a></strong><br/>
      <sub>Детальная матрица <code>F-01</code> – <code>F-10</code></sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="33%">
      <strong><a href="#4-нефункциональные-требования-nf-01--nf-06">4. Нефункциональные</a></strong><br/>
      <sub>Безопасность, скорость и UI <code>NF-01</code> – <code>NF-06</code></sub>
    </td>
    <td align="center" width="33%">
      <strong><a href="#5-обработка-ошибочных-состояний-err-01--err-06">5. Обработка ошибок</a></strong><br/>
      <sub>Реакция UI и логирование <code>ERR-01</code> – <code>ERR-06</code></sub>
    </td>
    <td align="center" width="33%">
      <strong><a href="#6-перспективный-бэклог-roadmap-v11--v20">6. Roadmap v1.1–v2.0</a></strong><br/>
      <sub>План развития (без видеозвонков) <code>R-01</code> – <code>R-04</code></sub>
    </td>
  </tr>
</table>

---

## 1. Визуальная карта трассировки

> Схема иллюстрирует сквозную прослеживаемость каждого требования из ТЗ через сценарии использования, пользовательский интерфейс и модули `.NET 10` до приёмочных тестов ПМИ.

```mermaid
flowchart LR
    subgraph REQ["📄 ТЗ (АИС.PEERUP.ТЗ-01)"]
        direction TB
        F["🟢 F-01 .. F-10<br/>Функциональные"]
        NF["🔵 NF-01 .. NF-06<br/>Нефункциональные"]
        ERR["🟠 ERR-01 .. ERR-06<br/>Исключения"]
    end

    subgraph DESIGN["🎨 Проектирование (ЧП2)"]
        direction TB
        UC["Use Cases<br/>UC-01 .. UC-04"]
        UI["6 экранов Figma<br/>& Avalonia AXAML"]
    end

    subgraph IMPL["⚙️ Кодовая база (.NET 10)"]
        direction TB
        VM["ViewModels<br/>(MVVM)"]
        CORE["Services & Core<br/>(MatchingEngine)"]
        DB["EF Core & SQL Server<br/>(8 таблиц PeerUPDb)"]
    end

    subgraph QA["✅ Испытания (ЧП4)"]
        TC["ПМИ ГОСТ 19.301-79<br/>TC-01 .. TC-16"]
    end

    F --> UC --> UI --> VM --> CORE --> DB --> TC
    NF --> CORE
    NF --> DB
    ERR --> VM
    ERR --> CORE

    style REQ fill:#0F172A,stroke:#6366F1,stroke-width:2px,color:#F8FAFC
    style DESIGN fill:#0F172A,stroke:#8B5CF6,stroke-width:2px,color:#F8FAFC
    style IMPL fill:#0F172A,stroke:#10B981,stroke-width:2px,color:#F8FAFC
    style QA fill:#0F172A,stroke:#F59E0B,stroke-width:2px,color:#F8FAFC
```

---

## 2. Сводный дашборд покрытия

| Категория требований | Идентификаторы | Кол-во | Сценарии | Тесты ПМИ | Индекс покрытия | Статус этапа ЧП2 |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| 🟢 **Функциональные (MVP)** | `F-01` – `F-10` | **10** | `UC-01` – `UC-04` | `TC-01` – `TC-10` | ![100%](https://progress-bar.xyz/100/?scale=100&title=Покрыто&width=110&color=10B981) | 🟦 1 · 🟨 9 |
| 🔵 **Нефункциональные (MVP)** | `NF-01` – `NF-06` | **6** | Сквозные | `TC-11` – `TC-16` | ![100%](https://progress-bar.xyz/100/?scale=100&title=Покрыто&width=110&color=6366F1) | 🟦 4 · 🟨 2 |
| 🟠 **Обработка ошибок (MVP)** | `ERR-01` – `ERR-06` | **6** | `UC-01` – `UC-04` | `TC-01` – `TC-10` | ![100%](https://progress-bar.xyz/100/?scale=100&title=Покрыто&width=110&color=F59E0B) | 🟨 6 |
| 🟣 **Перспективные (Roadmap)** | `R-01` – `R-04` | **4** | Post-MVP | `v1.1` – `v2.0` | ![Plan](https://progress-bar.xyz/0/?scale=100&title=В_плане&width=110&color=8B5CF6) | ⬜ 4 |

<details>
<summary><strong>💡 Показать расшифровку статусов жизненного цикла</strong></summary>
<br/>

* 🟦 **`Спроектировано`** — утверждены контракты интерфейсов, формулы расчёта и структура таблиц БД (этап ЧП2).
* 🟨 **`В разработке`** — ведётся написание бизнес-логики, вёрстка AXAML-представлений и интеграция с БД (этап ЧП2–ЧП3).
* 🟩 **`Реализовано`** — функционал влит в основную ветку, проверен на ревью и готов к приёмочным испытаниям (этап ЧП3–ЧП4).
* ⬜ **`Запланировано`** — задачи вынесены в перспективный план развития после сдачи `MVP v1.0`.

</details>

---

## 3. Функциональные требования (`F-01` – `F-10`)

| ID | Требование (ТЗ `АИС.PEERUP.ТЗ-01`) | Сценарий / Ошибки | Таблицы БД (`PeerUPDb`) | Модули и классы (`src/PeerUP.Desktop/`) | Экран UI | Тест | Статус |
| :---: | :--- | :---: | :--- | :--- | :--- | :---: | :---: |
| **`F-01`** | **Регистрация пользователя**<br><sub>Создание учётной записи по email и паролю с проверкой уникальности логина</sub> | `UC-01`<br>`ERR-01` | `Users` | `Interfaces/IAuthService.cs`<br>`Services/AuthService.cs`<br>`Core/PasswordHasher.cs`<br>`ViewModels/LoginViewModel.cs` | **Экран 1:** Вход и регистрация<br>(`AuthView.axaml`) | `TC-01` | 🟨 `В разработке` |
| **`F-02`** | **Авторизация пользователя**<br><sub>Аутентификация зарегистрированного студента по логину и паролю</sub> | `UC-01`<br>`ERR-01`<br>`ERR-04` | `Users`<br>`Profiles` | `Interfaces/IAuthService.cs`<br>`Services/AuthService.cs`<br>`Core/PasswordHasher.cs`<br>`ViewModels/LoginViewModel.cs` | **Экран 1:** Вход и регистрация<br>(`AuthView.axaml`) | `TC-02` | 🟨 `В разработке` |
| **`F-03`** | **Управление профилем и слотами**<br><sub>Заполнение и редактирование анкеты, вуза, дисциплин, целей и расписания</sub> | `UC-01`<br>`UC-04`<br>`ERR-02`<br>`ERR-04` | `Profiles`<br>`Subjects`<br>`StudyGoals`<br>`ProfileSubjects`<br>`AvailabilitySlots` | `Services/ProfileService.cs`<br>`ViewModels/ProfileViewModel.cs`<br>`Data/AppDbContext.cs` | **Экран 2:** Мастер профиля<br>(`MainView.axaml`) | `TC-03` | 🟨 `В разработке` |
| **`F-04`** | **Расчёт совместимости (Матчинг)**<br><sub>Автоматический взвешенный скоринг кандидатов в диапазоне `0–100 %`</sub> | `UC-02`<br>`UC-04`<br>`ERR-02` | `Profiles`<br>`ProfileSubjects`<br>`AvailabilitySlots` | `Core/MatchingEngine.cs`<br>`ViewModels/SearchViewModel.cs` | **Экран 3:** Витрина напарников<br>(`MainView.axaml`) | `TC-04` | 🟦 `Спроектировано` |
| **`F-05`** | **Поиск и фильтрация кандидатов**<br><sub>Сортировка выдачи по убыванию совпадения, фильтры по предмету и цели</sub> | `UC-02`<br>`ERR-02`<br>`ERR-04` | `Profiles`<br>`Subjects`<br>`StudyGoals`<br>`ProfileSubjects` | `ViewModels/SearchViewModel.cs`<br>`Data/AppDbContext.cs` | **Экран 3:** Витрина напарников<br>**Экран 4:** Детальная анкета | `TC-05` | 🟨 `В разработке` |
| **`F-06`** | **Отправка запроса напарнику**<br><sub>Направление заявки выбранному кандидату со статусом «Ожидает подтверждения»</sub> | `UC-02`<br>`ERR-03`<br>`ERR-04` | `BuddyRequests` | `Interfaces/IRequestService.cs`<br>`Services/RequestService.cs`<br>`ViewModels/SearchViewModel.cs` | **Экран 4:** Модальное окно детальной анкеты | `TC-06` | 🟨 `В разработке` |
| **`F-07`** | **Обработка входящих заявок**<br><sub>Просмотр входящих запросов, принятие (`Status = 1`) или отклонение (`Status = 2`)</sub> | `UC-03`<br>`ERR-03`<br>`ERR-04` | `BuddyRequests` | `Interfaces/IRequestService.cs`<br>`Services/RequestService.cs`<br>`Core/BackgroundSyncWorker.cs`<br>`ViewModels/RequestsViewModel.cs` | **Экран 5:** Центр заявок<br>(«Входящие» / «Исходящие») | `TC-07` | 🟨 `В разработке` |
| **`F-08`** | **Приватный текстовый чат**<br><sub>Обмен сообщениями после взаимного подтверждения заявки (`Status == 1`)</sub> | `UC-03`<br>`ERR-04`<br>`ERR-06` | `BuddyRequests`<br>`ChatMessages` | `Interfaces/IChatService.cs`<br>`Services/ChatService.cs`<br>`Core/BackgroundSyncWorker.cs`<br>`ViewModels/ChatViewModel.cs` | **Экран 6:** Пространство чата<br>(`ChatView.axaml`) | `TC-08` | 🟨 `В разработке` |
| **`F-09`** | **Интеграция с внешним REST API**<br><sub>Загрузка справочника университетов через `HttpClient` (`IHttpClientFactory`)</sub> | `UC-01`<br>`ERR-05` | `Profiles` | `Interfaces/IExternalApiClient.cs`<br>`Services/ExternalApiClient.cs`<br>`App.axaml.cs` (`AddHttpClient`) | **Экран 2:** Мастер профиля<br>(выбор вуза) | `TC-09` | 🟨 `В разработке` |
| **`F-10`** | **Системное логирование**<br><sub>Запись событий запуска, авторизации, сетевых запросов и ошибок в `/logs`</sub> | `UC-01` – `UC-04`<br>`ERR-01` – `ERR-05` | Файловая система<br>(`/logs/peerup_*.log`) | `Services/FileLogger.cs`<br>`Program.cs` | Фоновый системный компонент | `TC-10` | 🟨 `В разработке` |

---

## 4. Нефункциональные требования (`NF-01` – `NF-06`)

| ID | Категория и описание требования | Целевая метрика | Архитектурная и кодовая реализация | Тест | Статус |
| :---: | :--- | :---: | :--- | :---: | :---: |
| **`NF-01`** | **Производительность и время отклика**<br><sub>Сохранение анкеты, отправка заявки и расчёт списка кандидатов (до `1 000` профилей)</sub> | **`≤ 2,0 сек`** | Индексы в `AppDbContext.cs`, чтение через `AsNoTracking()`, оптимизированный скоринг в `MatchingEngine.cs` | `TC-11` | 🟦 `Спроектировано` |
| **`NF-02`** | **Криптографическая защита паролей**<br><sub>Хранение паролей в таблицах SQL Server исключительно в виде солёного хеша</sub> | **`0` открытых**<br>паролей в БД | Модуль `Core/PasswordHasher.cs` (`SHA-256` с солью / `BCrypt`), поле `Users.PasswordHash` (`NVARCHAR(256)`) | `TC-12` | 🟦 `Спроектировано` |
| **`NF-03`** | **Защита от SQL-инъекций**<br><sub>Выполнение всех операций с БД через параметризованные запросы ORM</sub> | **`100 %`** запросов<br>через EF Core | `Data/AppDbContext.cs`, типизированные LINQ-запросы в слое `Services/*` без строковой конкатенации | `TC-13` | 🟦 `Спроектировано` |
| **`NF-04`** | **Асинхронность и отзывчивость UI**<br><sub>Выполнение всех операций с БД и сетью без блокировки основного потока Avalonia</sub> | **`100 %`** I/O<br>через `async/await` | Асинхронные команды и методы во всех `ViewModels/*`, `Services/*` и `Data/*` | `TC-14` | 🟦 `Спроектировано` |
| **`NF-05`** | **Эргономика и соответствие UI-kit**<br><sub>Соответствие макетам Figma («Academic Dark Glass & Neon Focus»)</sub> | **`6` экранов**<br>путь **`≤ 4` шагов** | Разметка `Views/*.axaml`, словарь стилей `Styles/AppTheme.axaml`, графика `Assets/*` | `TC-15` | 🟨 `В разработке` |
| **`NF-06`** | **Развёртывание на чистой среде**<br><sub>Компиляция и запуск решения на чистом ПК с `.NET 10` и `MS SQL Server`</sub> | **Без правки**<br>исходного кода | Решение `PeerUP.sln`, миграции `Data/Migrations/*`, сидер `Data/DbSeeder.cs`, `appsettings.json` | `TC-16` | 🟨 `В разработке` |

---

## 5. Обработка ошибочных состояний (`ERR-01` – `ERR-06`)

| Код | Условие возникновения | Требования | Обработчик в коде | Реакция интерфейса (UI) и запись в журнал (`/logs`) |
| :---: | :--- | :---: | :--- | :--- |
| **`ERR-01`** | Пустые поля, неверный формат email, пароль `< 6` символов, дубликат логина или неверный пароль | `F-01`, `F-02`<br>`NF-02` | `LoginViewModel`<br>`AuthService` | Подсветка поля рамкой `#EF4444`, вывод подсказки под полем, запись уровня **`Warn`** в лог |
| **`ERR-02`** | Переход к поиску напарников при отсутствии выбранных предметов или свободных слотов в анкете | `F-03`, `F-04`<br>`F-05` | `SearchViewModel`<br>`MatchingEngine` | Отображение заглушки `Empty State` с кнопкой заполнения профиля; исключение деления на ноль |
| **`ERR-03`** | Повторная отправка заявки тому же кандидату или конфликт при ответе на отозванный запрос | `F-06`, `F-07` | `RequestService`<br>`RequestsViewModel` | Блокировка кнопки («Запрос отправлен»), всплывающее уведомление `Toast` и автообновление списка |
| **`ERR-04`** | Недоступность MS SQL Server, неверная строка подключения в `appsettings.json` или таймаут БД | `F-02` – `F-08`<br>`NF-06` | `AppDbContext`<br>`Services/*` | Модальное окно «Не удалось подключиться к базе данных» с кнопкой «Повторить», запись **`Error + StackTrace`** |
| **`ERR-05`** | Отсутствие интернета, таймаут `> 5 сек` или код `HTTP 5xx` от внешнего сервиса справочника вузов | `F-09`, `NF-04` | `ExternalApiClient` | Переключение на локальный резервный справочник вузов без блокировки работы, запись **`Warn / Error`** |
| **`ERR-06`** | Попытка отправить пустое сообщение, пробелы или текст длиной свыше `1 000` символов в чате | `F-08` | `ChatViewModel`<br>`ChatView.axaml` | Деактивация кнопки отправки при пустом поле, ограничение ввода `MaxLength="1000"` со счётчиком |

---

## 6. Перспективный бэклог (`Roadmap v1.1 – v2.0`)

> **Примечание:** функции ниже выходят за границы двухнедельного спринта `MVP v1.0` и запланированы на последующие итерации развития продукта (`docs/roadmap.md`).

| ID | Перспективная функциональность | Целевой релиз | Роли доступа | Планируемые изменения архитектуры и БД |
| :---: | :--- | :---: | :---: | :--- |
| **`R-01`** | **Система рейтингов и текстовых отзывов**<br><sub>Оценка напарника по итогам проведённых учебных занятий и публикация отзывов</sub> | `v1.1` (Спринт 2) | `Студент` | Добавление таблицы `Reviews`, расширение `ProfileViewModel` и карточки профиля |
| **`R-02`** | **Всплывающие Desktop-уведомления**<br><sub>Нативные системные уведомления о новых входящих заявках и сообщениях</sub> | `v1.1` (Спринт 2) | `Студент` | Расширение `BackgroundSyncWorker` и подключение системных уведомлений Avalonia |
| **`R-03`** | **Импорт расписания и экспорт аналитики**<br><sub>Автозагрузка свободных слотов через API вузов и выгрузка статистики обучения</sub> | `v1.2` (Спринт 3) | `Студент` | Новые методы в `ExternalApiClient`, модуль экспорта отчётов в форматах `CSV` / `PDF` |
| **`R-04`** | **Модерация, администрирование и ML-подбор**<br><sub>Ролевая модель доступа, панель модерации жалоб и ML-алгоритм рекомендаций</sub> | `v2.0` (Спринт 4) | `Модератор`<br>`Администратор` | Внедрение RBAC-авторизации, таблиц `Reports` и `ModerationLogs`, переход с эвристики на ML-модель |

---

<div align="center">
  <img src="https://capsule-render.vercel.app/api?type=waving&color=0:10B981,50:6366F1,100:0F172A&height=100&section=footer" width="100%" alt="PeerUP Footer"/>
  <sub><strong>АИС «PeerUP»</strong> · РПО-ХАКАТОН-2026 · Документ актуализирован к ЧП2 (Product Owner: Р. Филиппов)</sub>
</div>
