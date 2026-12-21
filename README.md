# Лабораторная работа. Миграции EF Core: версионирование схемы базы данных PostgreSQL

**Дисциплина:** C#
**Аудитория:** СПО, 3 курс, специальность 09.02.07 «Информационные системы и программирование»
**Стек:** C# / .NET 10 (SDK 10.0.x), EF Core 10, Npgsql.EntityFrameworkCore.PostgreSQL 10, PostgreSQL 17 в Docker, локальный инструмент `dotnet-ef` 10.0.16, Git. ОС: Windows или Linux (все команды одинаковы для обеих ОС).

> Состав репозитория: `README.md` — текст лабораторной (этот файл), `report.md` — шаблон отчёта, `.gitignore` — исключения для Git. Проект `LibraryApp` вы создаёте сами в своём форке по шагам раздела 4.4.

## 1. Цель и планируемые результаты

**Цель:** научиться изменять схему базы данных PostgreSQL вслед за изменением модели EF Core с помощью миграций: создавать миграции, применять их, откатывать и получать SQL-скрипт.

**Планируемые результаты.** После работы студент:
- объясняет назначение миграций и отличие от `EnsureCreated()`;
- настраивает подключение EF Core к PostgreSQL, храня строку подключения в `appsettings.json`;
- создаёт и применяет миграции, переносит изменения модели в существующую БД без потери данных;
- откатывает миграцию и применяет её повторно, получает SQL-скрипт миграций;
- работает с проектом в Git через форк репозитория и оформляет отчёт в Markdown.

**Задание (одно на всю работу).** Разработать консольное приложение «Библиотека»: две связанные таблицы (`Authors` и `Books`), строка подключения из `appsettings.json`, полный цикл миграций (создание → применение → изменение модели → вторая миграция → откат → повторное применение) и самостоятельно добавить книге год издания с помощью третьей миграции. Разделы 5.1–5.6 — это шаги выполнения одного задания, а не отдельные задачи.

## 2. Программное обеспечение и оборудование

- ПК с ОС Windows 10/11 или Linux, доступ в интернет (Docker Hub, NuGet).
- .NET SDK 10.0.x, Docker Desktop (Windows) или Docker Engine (Linux), Git, терминал, редактор кода (Visual Studio с поддержкой .NET 10, VS Code с C# Dev Kit или Rider).

## 3. Краткие теоретические сведения

**Зачем нужны миграции.** `EnsureCreated()` создаёт таблицы по модели, только если базы ещё нет, и ничего не делает, если модель изменилась: база остаётся со старой схемой. Миграция — это файл на C# с методами `Up()` (перевести БД на новую версию схемы) и `Down()` (вернуть предыдущую). Миграции применяются по очереди, а сведения о применённых EF Core хранит в самой БД — в таблице `__EFMigrationsHistory`. Благодаря этому EF всегда знает, какие изменения уже выполнены, а какие ещё нужно применить.

**Как EF строит миграцию.** В проекте хранится снимок модели — `AppDbContextModelSnapshot.cs`. При команде `migrations add` EF сравнивает текущую модель с этим снимком, находит отличия (новая таблица, колонка, изменение длины и т. п.) и записывает их в новую миграцию, после чего обновляет снимок. Поэтому в одной миграции оказывается только то, что изменилось с прошлого раза.

**Цикл работы с миграциями**

| Что делаем | Команда | Результат |
|---|---|---|
| Меняем модель | правим классы сущностей или `OnModelCreating` | — |
| Создаём миграцию | `dotnet ef migrations add Имя` | в `Migrations/` появляются `<дата>_Имя.cs`, `<дата>_Имя.Designer.cs`, обновляется снимок |
| Применяем | `dotnet ef database update` | выполняет `Up()` всех неприменённых миграций |
| Откатываем до нужной | `dotnet ef database update ИмяМиграции` | выполняет `Down()` миграций новее указанной |
| Смотрим список | `dotnet ef migrations list` | применённые и неприменённые (с пометкой `(Pending)`) миграции |
| Получаем SQL | `dotnet ef migrations script -o migrate.sql` | SQL-скрипт всех миграций |
| Удаляем последнюю | `dotnet ef migrations remove` | только если она ещё **не** применена к БД |
| Проверяем модель | `dotnet ef migrations has-pending-model-changes` | есть ли изменения модели без миграции |

**Файлы миграций — часть исходного кода.** Папку `Migrations/` коммитят в Git: по ней другие разработчики и преподаватель применяют те же изменения. Уже применённую другими миграцию не редактируют — при изменении схемы создают новую. Откат не бесплатный: `Down()` добавленной колонки удаляет её вместе с данными.

**Строка подключения.** Хранится в `appsettings.json` в секции `ConnectionStrings`, читается через `ConfigurationBuilder`. В `OnConfiguring` контекста строка берётся из файла; её можно переопределить переменной окружения `ConnectionStrings__DefaultConnection` (PowerShell: `$env:ConnectionStrings__DefaultConnection = "..."`, bash: `export ConnectionStrings__DefaultConnection="..."`), не меняя файл. `dotnet ef` не выполняет `Program.cs`: инструмент сам создаёт `AppDbContext` и вызывает `OnConfiguring`, поэтому конфигурация должна работать и без запуска приложения — файл копируется в папку сборки, а путь берётся от `AppContext.BaseDirectory`.

**PostgreSQL в Docker.** Контейнер `postgres:17` хранит данные и после `docker stop`/`docker start`; удаление `docker rm` базу стирает.

## 4. Подготовка среды

### 4.1. Проверьте инструменты

**Зачем:** убедиться, что на компьютере есть нужные версии инструментов, — EF Core 10 работает только на .NET 10, а `dotnet-ef` должен быть той же основной версии, что и EF Core в проекте.

```bash
dotnet --version
docker --version
git --version
```

Ожидается .NET SDK `10.0.x`, установленный и запущенный Docker (на Linux — работает служба `docker`), Git. На Linux при ошибке `permission denied` от `docker` используйте `sudo docker ...` или добавьте пользователя в группу `docker`.

### 4.2. Форк и клон репозитория

1. Откройте этот репозиторий на GitHub и нажмите **Fork**.

**Зачем:** форк — это ваша личная копия репозитория курса; из неё вы сдаёте работу, и преподаватель может открыть её по ссылке, не трогая общий репозиторий.

2. **Зачем:** склонировать свой форк — значит получить файлы на компьютер, а отдельная ветка `lab-migrations` держит лабораторную отдельно от остальных работ и позволяет отправить только её.

```bash
git clone <URL вашего форка>
cd ef-core-migrations-lab
git checkout -b lab-migrations
```

3. **Зачем:** без имени и почты Git не сможет записать автора коммита и попросит их при первом же коммите.

```bash
git config --global user.name "Иван Иванов"
git config --global user.email "ivan@example.com"
```

### 4.3. Контейнер PostgreSQL

**Зачем:** СУБД разворачивается в контейнере, а не ставится в систему, — это быстро и одинаково работает на Windows и Linux; параметры сразу задают пароль, создают базу `library_db` и открывают порт 5432 на вашем компьютере.

```bash
docker run --name library-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=library_db -p 5432:5432 -d postgres:17
```

- Порт занят (`port is already allocated`) → замените `-p 5432:5432` на `-p 5433:5432` и укажите `Port=5433` в строке подключения.
- `Conflict. The container name "/library-pg" is already in use` → контейнер уже создан: `docker start library-pg`.

**Зачем:** проверить, что контейнер запущен и PostgreSQL уже принимает подключения, — контейнер стартует несколько секунд, и без проверки первая же команда может упасть с ошибкой соединения.

```bash
docker ps
docker exec library-pg pg_isready -U postgres
```

Ожидается `accepting connections`. Если выводит `no response`, подождите 5–10 секунд и повторите.

### 4.4. Проект и пакеты (в корне репозитория)

**Зачем:** создать пустой консольный проект под .NET 10 — в нём мы будем описывать модель и подключать EF Core.

```bash
dotnet new console -n LibraryApp -f net10.0
cd LibraryApp
```

**Зачем:** поставить утилиту миграций локально для проекта и зафиксировать её версию в `.config/dotnet-tools.json`; этот файл коммитится, и после клонирования любой получит ту же версию командой `dotnet tool restore`.

```bash
dotnet new tool-manifest
dotnet tool install dotnet-ef --version 10.0.16
```

**Зачем:** подключить провайдер PostgreSQL, инструменты проектирования EF Core (без них `dotnet ef` не найдёт контекст) и библиотеки чтения конфигурации из JSON и переменных окружения.

```bash
dotnet add package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.4
dotnet add package Microsoft.EntityFrameworkCore.Design --version 10.0.16
dotnet add package Microsoft.Extensions.Configuration.Json --version 10.0.16
dotnet add package Microsoft.Extensions.Configuration.EnvironmentVariables --version 10.0.16
```

| Пакет | Зачем нужен |
|---|---|
| `Npgsql.EntityFrameworkCore.PostgreSQL` | превращает команды EF Core в SQL диалекта PostgreSQL |
| `Microsoft.EntityFrameworkCore.Design` | нужен во время разработки: с ним работают команды `dotnet ef` |
| `Microsoft.Extensions.Configuration.Json` | даёт `ConfigurationBuilder`, читающий `appsettings.json` |
| `Microsoft.Extensions.Configuration.EnvironmentVariables` | позволяет переопределить строку подключения переменной окружения, не редактируя файл |

**Зачем:** убедиться, что утилита миграций доступна именно в этом проекте; если команда не найдена, значит, локальный инструмент не восстановлен.

```bash
dotnet ef --version
```

Должно вывести `Entity Framework Core .NET Command-line Tools` и `10.0.16`. Если команда не найдена — выполните из папки `LibraryApp`: `dotnet tool restore`.

## 5. Ход работы

### 5.1. Модель, контекст и строка подключения

**Зачем:** описать предметную область в коде — именно модель EF Core сравнивает со снимком и превращает в таблицы и ограничения.

**`Models/Author.cs`** — автор; коллекция `Books` задаёт связь «один-ко-многим», по ней EF создаст внешний ключ.

```csharp
namespace LibraryApp.Models;

public class Author
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public List<Book> Books { get; set; } = new();
}
```

**`Models/Book.cs`** — книга; свойства `AuthorId` и `Author` связывают её с автором.

```csharp
namespace LibraryApp.Models;

public class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int AuthorId { get; set; }
    public Author? Author { get; set; }
}
```

**`Data/AppDbContext.cs`** — контекст: через него EF узнаёт модель, а `OnConfiguring` сообщает, куда подключаться. `SetBasePath(AppContext.BaseDirectory)` указывает на папку сборки, поэтому `appsettings.json` должен копироваться туда; `AddEnvironmentVariables()` даёт возможность переопределить строку подключения без правки файла.

```csharp
using LibraryApp.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LibraryApp.Data;

public class AppDbContext : DbContext
{
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Book> Books => Set<Book>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (optionsBuilder.IsConfigured)
        {
            return;
        }

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "В appsettings.json не найдена строка подключения DefaultConnection");

        optionsBuilder.UseNpgsql(connectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Author>()
            .Property(a => a.FullName)
            .HasMaxLength(150)
            .IsRequired();

        modelBuilder.Entity<Book>()
            .Property(b => b.Title)
            .HasMaxLength(200)
            .IsRequired();
    }
}
```

**`appsettings.json`** (рядом с `LibraryApp.csproj`) — здесь хранится строка подключения, чтобы не прописывать её в коде и при необходимости менять в одном месте.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=library_db;Username=postgres;Password=postgres"
  }
}
```

**Зачем:** добавить в `.csproj` копирование `appsettings.json` в папку сборки — без этого ни приложение, ни `dotnet ef` не найдут файл по пути `AppContext.BaseDirectory`. Вставьте перед закрывающим тегом `</Project>`:

```xml
  <ItemGroup>
    <None Update="appsettings.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </None>
  </ItemGroup>
```

**`Program.cs`** — консольное меню для работы с данными; строка `db.Database.Migrate()` при каждом запуске сама применяет неприменённые миграции, поэтому схема будет догонять код автоматически.

```csharp
using LibraryApp.Data;
using LibraryApp.Models;
using Microsoft.EntityFrameworkCore;

Console.OutputEncoding = System.Text.Encoding.UTF8;

using var db = new AppDbContext();
db.Database.Migrate();

while (true)
{
    Console.WriteLine();
    Console.WriteLine("=== Библиотека ===");
    Console.WriteLine("1 - показать каталог");
    Console.WriteLine("2 - добавить автора");
    Console.WriteLine("3 - добавить книгу");
    Console.WriteLine("0 - выход");
    Console.Write("Ваш выбор: ");

    var choice = Console.ReadLine();

    if (choice == "0")
    {
        break;
    }

    if (choice == "1")
    {
        ShowCatalog(db);
    }
    else if (choice == "2")
    {
        AddAuthor(db);
    }
    else if (choice == "3")
    {
        AddBook(db);
    }
    else
    {
        Console.WriteLine("Нет такого пункта меню.");
    }
}

static void ShowCatalog(AppDbContext db)
{
    var books = db.Books
        .Include(b => b.Author)
        .OrderBy(b => b.Title)
        .ToList();

    if (books.Count == 0)
    {
        Console.WriteLine("Каталог пуст.");
        return;
    }

    foreach (var book in books)
    {
        Console.WriteLine($"{book.Id}. {book.Title} — {book.Author?.FullName}");
    }
}

static void AddAuthor(AppDbContext db)
{
    Console.Write("ФИО автора: ");
    var fullName = Console.ReadLine()?.Trim();

    if (string.IsNullOrWhiteSpace(fullName))
    {
        Console.WriteLine("ФИО не может быть пустым.");
        return;
    }

    db.Authors.Add(new Author { FullName = fullName });
    db.SaveChanges();
    Console.WriteLine("Автор добавлен.");
}

static void AddBook(AppDbContext db)
{
    var authors = db.Authors.OrderBy(a => a.FullName).ToList();

    if (authors.Count == 0)
    {
        Console.WriteLine("Сначала добавьте хотя бы одного автора.");
        return;
    }

    foreach (var author in authors)
    {
        Console.WriteLine($"{author.Id} - {author.FullName}");
    }

    Console.Write("Id автора: ");
    if (!int.TryParse(Console.ReadLine(), out var authorId) || !authors.Any(a => a.Id == authorId))
    {
        Console.WriteLine("Автор с таким Id не найден.");
        return;
    }

    Console.Write("Название книги: ");
    var title = Console.ReadLine()?.Trim();

    if (string.IsNullOrWhiteSpace(title))
    {
        Console.WriteLine("Название не может быть пустым.");
        return;
    }

    db.Books.Add(new Book { Title = title, AuthorId = authorId });
    db.SaveChanges();
    Console.WriteLine("Книга добавлена.");
}
```

**Зачем:** проверить, что проект собирается, — `dotnet ef` тоже сначала собирает проект, и ошибки компиляции остановят миграции. Запускать `dotnet run` до шага 5.2.3 не нужно.

```bash
dotnet build
```

Сборка без ошибок (0 ошибок).

### 5.2. Первая миграция

#### 5.2.1. Создайте миграцию

**Зачем:** получить в виде C#-файла описание того, как из пустой базы получить вашу схему; база при этом не изменяется — EF лишь сравнивает модель со снимком и записывает отличия в `Up()` и `Down()`.

```bash
dotnet ef migrations add InitialCreate
```

Ожидаемый вывод: сообщение об успешной сборке и в конце `Done. To undo this action, use 'ef migrations remove'`.

В папке `Migrations/` появились три файла: `<дата>_InitialCreate.cs`, `<дата>_InitialCreate.Designer.cs`, `AppDbContextModelSnapshot.cs`.

#### 5.2.2. Изучите сгенерированный код

**Зачем:** увидеть, что миграция — это обычный C#, по которому понятно, какие таблицы, ключи и индексы появятся в базе, и как они будут убраны при откате. Откройте `..._InitialCreate.cs` — в `Up()` должно быть:

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.CreateTable(
        name: "Authors",
        columns: table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_Authors", x => x.Id);
        });

    migrationBuilder.CreateTable(
        name: "Books",
        columns: table => new
        {
            Id = table.Column<int>(type: "integer", nullable: false)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            AuthorId = table.Column<int>(type: "integer", nullable: false)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_Books", x => x.Id);
            table.ForeignKey(
                name: "FK_Books_Authors_AuthorId",
                column: x => x.AuthorId,
                principalTable: "Authors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        });

    migrationBuilder.CreateIndex(
        name: "IX_Books_AuthorId",
        table: "Books",
        column: "AuthorId");
}
```

Обратите внимание: `Id` получил стратегию `IdentityByDefaultColumn` (автоинкремент), строки — ограничения длины из `OnModelCreating`, а для внешнего ключа EF сам создал индекс `IX_Books_AuthorId`. В `Down()` — обратные операции, удаление таблиц.

#### 5.2.3. Примените миграцию

**Зачем:** выполнить `Up()` миграции на реальной базе и записать её имя в таблицу `__EFMigrationsHistory`, чтобы EF больше не применял её повторно.

```bash
dotnet ef database update
```

Ожидаемый вывод: `Applying migration '..._InitialCreate'.` и `Done.`

#### 5.2.4. Проверьте результат в psql

**Зачем:** убедиться, что миграция действительно создала ожидаемые таблицы и ограничения; заодно увидите, что EF хранит имена в PascalCase, поэтому в psql их нужно брать в двойные кавычки.

```bash
docker exec -it library-pg psql -U postgres -d library_db
```

Внутри psql выполните:

```sql
\dt
\d "Books"
SELECT * FROM "__EFMigrationsHistory";
\q
```

**Чекпоинт:** `\dt` показывает таблицы `"Authors"`, `"Books"`, `"__EFMigrationsHistory"`; `\d "Books"` — колонки `Id`, `Title`, `AuthorId`, внешний ключ на `"Authors"` и индекс `IX_Books_AuthorId`; в истории миграций одна строка — ваша миграция `InitialCreate` с датой в начале.

### 5.3. Запуск приложения и данные

**Зачем:** наполнить базу реальными данными до изменения схемы, чтобы на шаге 5.4 убедиться: миграция добавила колонку, а записи остались на месте.

```bash
dotnet run
```

В меню:
1. `2` → добавьте автора: `Толстой Лев Николаевич`.
2. `3` → книга `Война и мир`, Id автора `1`.
3. `3` → книга `Анна Каренина`, Id автора `1`.
4. `1` → каталог должен вывести:

```text
1. Анна Каренина — Толстой Лев Николаевич
2. Война и мир — Толстой Лев Николаевич
```

5. `0` → выход.

**Зачем:** проверить, что данные действительно сохранились в базе, а не только отображаются в памяти приложения.

```bash
docker exec -it library-pg psql -U postgres -d library_db -c 'SELECT * FROM "Books";'
```

Ожидается две строки.

**Чекпоинт:** данные есть в БД, после повторного запуска приложения не пропадают.

### 5.4. Изменяем модель — вторая миграция

**Зачем:** поля `Country` в таблице ещё нет, поэтому сначала меняем модель; `string?` делает поле необязательным, чтобы новая колонка, допускающая `NULL`, добавилась к уже заполненной таблице без конфликта.

1. В `Models/Author.cs` добавьте свойство:

```csharp
public string? Country { get; set; }
```

2. В `Data/AppDbContext.cs` в `OnModelCreating` после настройки `FullName` добавьте ограничение длины — оно попадёт в тип колонки:

```csharp
modelBuilder.Entity<Author>()
    .Property(a => a.Country)
    .HasMaxLength(100);
```

3. В `Program.cs` замените метод `AddAuthor` целиком (теперь он спрашивает страну):

```csharp
static void AddAuthor(AppDbContext db)
{
    Console.Write("ФИО автора: ");
    var fullName = Console.ReadLine()?.Trim();

    if (string.IsNullOrWhiteSpace(fullName))
    {
        Console.WriteLine("ФИО не может быть пустым.");
        return;
    }

    Console.Write("Страна (можно пропустить): ");
    var country = Console.ReadLine()?.Trim();

    db.Authors.Add(new Author
    {
        FullName = fullName,
        Country = string.IsNullOrWhiteSpace(country) ? null : country
    });
    db.SaveChanges();
    Console.WriteLine("Автор добавлен.");
}
```

и одну строку в `ShowCatalog` замените на:

```csharp
Console.WriteLine($"{book.Id}. {book.Title} — {book.Author?.FullName} [{book.Author?.Country ?? "не указана"}]");
```

4. **Зачем:** создать миграцию, которая перенесёт изменение модели в базу; EF сравнит новую модель со снимком после `InitialCreate` и увидит ровно одно отличие — новую колонку.

```bash
dotnet ef migrations add AddAuthorCountry
```

В методе `Up()` новой миграции должно быть только добавление колонки:

```csharp
migrationBuilder.AddColumn<string>(
    name: "Country",
    table: "Authors",
    type: "character varying(100)",
    maxLength: 100,
    nullable: true);
```

5. **Зачем:** применить новую колонку к базе и проверить, что обе миграции считаются применёнными (пометка `(Pending)` означала бы, что миграция создана, но к базе ещё не применена).

```bash
dotnet ef database update
dotnet ef migrations list
```

Ожидается `Applying migration '..._AddAuthorCountry'.`, `Done.`; в списке — обе миграции без `(Pending)`.

6. **Зачем:** проверить, что приложение работает с новой схемой и что старые данные не пострадали.

```bash
dotnet run
```

Каталог на месте, у старого автора в квадратных скобках `[не указана]`. Добавьте второго автора, например `Пушкин Александр Сергеевич`, страна `Россия`, и книгу `Евгений Онегин`.

**Зачем:** убедиться, что у старой записи новая колонка `NULL`, а у новой — введённое значение.

```bash
docker exec -it library-pg psql -U postgres -d library_db -c 'SELECT * FROM "Authors";'
```

**Чекпоинт:** у первого автора `Country` = NULL, у второго — `Россия`; книги и авторы, созданные до миграции, сохранились.

### 5.5. Откат, повторное применение, SQL-скрипт

1. **Зачем:** проверить метод `Down()` — команда означает «привести базу к состоянию после `InitialCreate`», поэтому EF выполнит `Down()` миграций новее указанной. Приложение в этот момент не запускайте — иначе оно само применит миграцию обратно.

```bash
dotnet ef database update InitialCreate
```

Ожидается `Reverting migration '..._AddAuthorCountry'.` и `Done.`

2. **Зачем:** увидеть результат отката: колонка удалена вместе с данными (страна у Пушкина пропала), а остальные таблицы и записи не тронуты.

```bash
docker exec -it library-pg psql -U postgres -d library_db -c '\d "Authors"'
docker exec -it library-pg psql -U postgres -d library_db -c 'SELECT * FROM "Authors";'
```

3. **Зачем:** убедиться, что миграцию можно применить повторно и база снова соответствует модели (страна у существующих авторов снова будет `NULL` — откат удаляет данные безвозвратно).

```bash
dotnet ef database update
```

4. **Зачем:** получить те же изменения на языке SQL — скрипт нужен, когда базу обновляет администратор или конвейер развёртывания, у которого нет исходников и `dotnet ef`.

```bash
dotnet ef migrations script -o migrate.sql
```

Откройте `migrate.sql`: в нём есть создание таблицы `"__EFMigrationsHistory"`, команды `CREATE TABLE "Authors"`, `CREATE TABLE "Books"` и `ALTER TABLE "Authors" ADD "Country"`. После просмотра **удалите** `migrate.sql` — он не часть проекта.

5. **Зачем:** проверить, что в модели нет изменений, для которых не создана миграция; эту команду полезно выполнять перед коммитом, чтобы у других база обновилась так же, как у вас.

```bash
dotnet ef migrations has-pending-model-changes
```

Должно сообщить, что после последней миграции изменений модели нет.

### 5.6. Самостоятельная часть задания

1. В класс `Book` добавьте свойство `Year` типа `int` (год издания).
2. В `AddBook` спрашивайте год издания (целое число от 1000 до 2100); при неверном вводе выведите сообщение и не добавляйте книгу.
3. В `ShowCatalog` выводите год издания рядом с названием.
4. **Зачем:** создать третью миграцию под новое поле; тип `int` не допускает `NULL`, поэтому EF добавит колонку со значением по умолчанию `0` — иначе PostgreSQL не позволил бы добавить обязательную колонку в заполненную таблицу.

```bash
dotnet ef migrations add AddBookYear
dotnet ef database update
```

5. **Зачем:** убедиться, что старые книги получили `Year = 0`, а новая — введённый год, и что все три миграции применены.

```bash
docker exec -it library-pg psql -U postgres -d library_db -c 'SELECT "Title", "Year" FROM "Books";'
dotnet ef migrations list
dotnet ef migrations has-pending-model-changes
```

Ожидается: три миграции без `(Pending)` и сообщение об отсутствии изменений модели.

## 6. Типичные ошибки и диагностика

| Сообщение / симптом | Причина | Что делать |
|---|---|---|
| `Could not execute because the specified command or file was not found` при `dotnet ef` | не восстановлен локальный инструмент | из папки `LibraryApp`: `dotnet tool restore`; проверьте, что есть `.config/dotnet-tools.json` |
| `doesn't reference Microsoft.EntityFrameworkCore.Design` | не установлен пакет Design | `dotnet add package Microsoft.EntityFrameworkCore.Design --version 10.0.16` |
| `No DbContext was found in assembly 'LibraryApp'` | `AppDbContext` не `public` или проект не собирается | исправьте, выполните `dotnet build` |
| `Failed to connect to 127.0.0.1:5432` / `Connection refused` | контейнер остановлен или ещё не готов | `docker ps`, `docker start library-pg`, `docker exec library-pg pg_isready -U postgres` |
| `28P01: password authentication failed for user "postgres"` | пароль в строке подключения не совпадает с `POSTGRES_PASSWORD` | верните `Password=postgres` или пересоздайте контейнер: `docker rm -f library-pg` и `docker run ...` заново |
| `3D000: database "library_db" does not exist` | контейнер создан без `POSTGRES_DB=library_db` | пересоздайте контейнер с этим параметром |
| `The configuration file 'appsettings.json' was not found` | файл не копируется в папку сборки | проверьте `ItemGroup` с `CopyToOutputDirectory` в `.csproj`; файл должен лежать рядом с `.csproj` |
| `В appsettings.json не найдена строка подключения DefaultConnection` | опечатка в именах `ConnectionStrings` / `DefaultConnection` | сверьте имена с образцом |
| `relation "authors" does not exist` | в psql имя набрано без двойных кавычек | EF создаёт имена с заглавной буквы: `"Authors"` |
| `column "Country" of relation "Authors" does not exist` | вторая миграция не применена | `dotnet ef database update` |
| `PendingModelChangesWarning` при `dotnet run` | модель изменена, а миграция не создана | `dotnet ef migrations add <Имя>`, затем `dotnet ef database update` |
| `dotnet ef migrations remove` отказывается удалять миграцию | миграция уже применена к БД | сначала откат: `dotnet ef database update <предыдущая миграция>`, затем `remove` |
| `CS0246: не удалось найти тип или имя пространства имён "Author"` | нет `using LibraryApp.Models;` или файл не в папке `Models` | исправьте `using` / расположение файла |

## 7. Вопросы для защиты

1. Что такое миграция EF Core и чем она отличается от `EnsureCreated()`?
2. Где EF Core хранит сведения о применённых миграциях и зачем они нужны?
3. Что делают методы `Up()` и `Down()` в файле миграции?
4. Что произойдёт с данными таблицы при откате миграции, содержащей `AddColumn`?
5. Почему папку `Migrations/` хранят в Git вместе с кодом?
6. Откуда приложение берёт строку подключения и как переопределить её, не меняя `appsettings.json`?
7. Что делает `db.Database.Migrate()` при старте приложения?
8. Что произойдёт, если последнюю миграцию уже применили к БД, а потом вызвать `dotnet ef migrations remove`?
9. Почему после добавления `Book.Year` у старых книг появилось значение `0`?
10. Зачем нужен файл `AppDbContextModelSnapshot.cs` и как он используется при команде `migrations add`?

## 8. Форма сдачи

**Что должно быть в вашем форке репозитория (ветка `lab-migrations`):**
- папка `LibraryApp/` с проектом, `appsettings.json`, `.config/dotnet-tools.json` и папкой `Migrations/` (три миграции);
- заполненный `report.md` в корне репозитория (шаблон уже лежит в репозитории);
- `.gitignore`; в коммит **не** должны попасть `bin/`, `obj/`, `migrate.sql`.

**Зачем:** проверить, что в коммит попали только нужные файлы, — `bin/`, `obj/` и `migrate.sql` не должны уходить в репозиторий.

```bash
git status
```

**Зачем:** зафиксировать результат в ветке `lab-migrations` и отправить её в свой форк, чтобы работу можно было проверить по ссылке.

```bash
git add .
git commit -m "Лабораторная: миграции EF Core"
git push -u origin lab-migrations
```

Ссылку на форк и ветку отправьте преподавателю способом, указанным в курсе. Если требуется Pull Request — откройте его из ветки `lab-migrations` вашего форка в репозиторий курса.

**Как заполнять `report.md`:** вывод команд вставляйте в блоки кода, скриншоты можно приложить в папку `screenshots/` и вставить ссылками (не обязательно). Разделы отчёта соответствуют шагам работы, ответы на вопросы защиты — в конце.

**Самопроверка перед сдачей:**
- [ ] `dotnet ef migrations list` — три миграции, без `(Pending)`;
- [ ] `dotnet ef migrations has-pending-model-changes` — изменений модели нет;
- [ ] после перезапуска приложения каталог открывается, данные на месте;
- [ ] `git status` не показывает `bin/`, `obj/`, `migrate.sql`;
- [ ] `report.md` заполнен, вывод команд на месте.

**Защита:** ответы на вопросы раздела 7 и демонстрация `dotnet ef migrations list` и таблиц в psql.
