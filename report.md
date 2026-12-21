# Отчёт по лабораторной работе

## «Миграции EF Core: версионирование схемы базы данных PostgreSQL»

**Студент:** ______________________
**Группа:** ______________________
**Дата выполнения:** 21.12.2026
**ОС:** Windows 11

**Стек:** .NET SDK 10.0.405, EF Core 10.0.16, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4, PostgreSQL 17 в Docker (контейнер `library-pg`), локальный `dotnet-ef` 10.0.16, Git 2.45.1.

---

## 1. Подготовка среды

### 1.1. Проверка инструментов

```text
> dotnet --version
10.0.405

> docker --version
Docker version 29.7.2, build a7dcaa6

> git --version
git version 2.45.1.windows.1
```

### 1.2. Контейнер PostgreSQL

При запуске на порту 5432 оказался занят службой установленного в системе PostgreSQL 18. Согласно разделу 4.3 лабораторной работы порт контейнера заменён на 5433, а в строке подключения указано `Port=5433`.

```text
> docker run --name library-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=library_db -p 5433:5432 -d postgres:17
57194b137528e890bfacf41e65d278c6a1377b52908931cc7b0cfd704cbecc04

> docker ps --format "{{.Names}} | {{.Status}} | {{.Ports}}"
library-pg | Up 2 seconds | 0.0.0.0:5433->5432/tcp, [::]:5433->5432/tcp

> docker exec library-pg pg_isready -U postgres
/var/run/postgresql:5432 - accepting connections
```

### 1.3. Проект и пакеты

В корне репозитория создан проект `LibraryApp`, установлен локальный инструмент миграций и подключены пакеты указанных версий.

```text
> dotnet new console -n LibraryApp -f net10.0
> cd LibraryApp
> dotnet new tool-manifest
> dotnet tool install dotnet-ef --version 10.0.16
> dotnet add package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.4
> dotnet add package Microsoft.EntityFrameworkCore.Design --version 10.0.16
> dotnet add package Microsoft.Extensions.Configuration.Json --version 10.0.16
> dotnet add package Microsoft.Extensions.Configuration.EnvironmentVariables --version 10.0.16

> dotnet ef --version
Entity Framework Core .NET Command-line Tools
10.0.16
```

Манифест инструмента лежит в `LibraryApp/.config/dotnet-tools.json`, после переноса выполнена проверка `dotnet tool restore` (успешно) и `dotnet ef --version` (10.0.16).

Строка подключения в `LibraryApp/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5433;Database=library_db;Username=postgres;Password=postgres"
  }
}
```

---

## 2. Модель, контекст и строка подключения

Созданы файлы:

- `Models/Author.cs` — свойства `Id`, `FullName`, навигация `Books`;
- `Models/Book.cs` — свойства `Id`, `Title`, `AuthorId`, навигация `Author` (позже добавлено `Year`);
- `Data/AppDbContext.cs` — `DbSet<Author>`, `DbSet<Book>`, `OnConfiguring` с `ConfigurationBuilder` (`SetBasePath(AppContext.BaseDirectory)`, `AddJsonFile("appsettings.json")`, `AddEnvironmentVariables()`), ограничения в `OnModelCreating`: `Author.FullName` — 150 символов, `Book.Title` — 200 символов;
- `Program.cs` — консольное меню (каталог, добавление автора, добавление книги), при старте вызывается `db.Database.Migrate()`;
- в `LibraryApp.csproj` добавлено копирование `appsettings.json` в папку сборки (`CopyToOutputDirectory=PreserveNewest`).

Проверка сборки:

```text
> dotnet build --nologo
  LibraryApp -> C:\Users\MSI\Documents\MultiTool\HomeChats\Chat-19\ef-core-migrations-lab\LibraryApp\bin\Debug\net10.0\LibraryApp.dll

Сборка успешно завершена.
    Предупреждений: 0
    Ошибок: 0
```

---

## 3. Первая миграция InitialCreate

### 3.1. Создание миграции

```text
> dotnet ef migrations add InitialCreate
Build started...
Build succeeded.
Done. To undo this action, use 'ef migrations remove'
```

В папке `Migrations/` появились файлы:

```text
20261221034514_InitialCreate.cs
20261221034514_InitialCreate.Designer.cs
AppDbContextModelSnapshot.cs
```

### 3.2. Изучение сгенерированного кода

В `Up()` миграции `InitialCreate` EF создал таблицы `Authors` и `Books`. Для `Id` задана стратегия `NpgsqlValueGenerationStrategy.IdentityByDefaultColumn`, строковые колонки получили длины из `OnModelCreating`: `FullName` — `character varying(150)`, `Title` — `character varying(200)`. Для внешнего ключа создан индекс `IX_Books_AuthorId`, сам ключ — `FK_Books_Authors_AuthorId` с `ON DELETE CASCADE`:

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
        constraints: table => { table.PrimaryKey("PK_Authors", x => x.Id); });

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

В `Down()` — обратные операции: удаление индекса и таблиц.

### 3.3. Применение миграции

```text
> dotnet ef database update
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034514_InitialCreate'.
Done.
```

### 3.4. Проверка в psql

```text
> docker exec library-pg psql -U postgres -d library_db -c "\dt"
                 List of relations
 Schema |         Name          | Type  |  Owner
--------+-----------------------+-------+----------
 public | Authors               | table | postgres
 public | Books                 | table | postgres
 public | __EFMigrationsHistory | table | postgres
(3 rows)

> docker exec library-pg psql -U postgres -d library_db -c "\d \"Books\""
                                    Table "public.Books"
  Column  |          Type          | Collation | Nullable |             Default
----------+------------------------+-----------+----------+----------------------------------
 Id       | integer                |           | not null | generated by default as identity
 Title    | character varying(200) |           | not null |
 AuthorId | integer                |           | not null |
Indexes:
    "PK_Books" PRIMARY KEY, btree ("Id")
    "IX_Books_AuthorId" btree ("AuthorId")
Foreign-key constraints:
    "FK_Books_Authors_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "Authors"("Id") ON DELETE CASCADE

> docker exec library-pg psql -U postgres -d library_db -c "SELECT * FROM \"__EFMigrationsHistory\";"
         MigrationId          | ProductVersion
------------------------------+----------------
 20261221034514_InitialCreate | 10.0.16
(1 row)
```

Чекпоинт выполнен: таблицы и ограничения созданы, в истории одна миграция `InitialCreate`.

---

## 4. Запуск приложения и наполнение данными

Добавлены автор «Толстой Лев Николаевич» и книги «Война и мир», «Анна Каренина».

```text
=== Библиотека ===
1 - показать каталог
2 - добавить автора
3 - добавить книгу
0 - выход
Ваш выбор: ФИО автора: Автор добавлен.
...
Ваш выбор: 2. Анна Каренина — Толстой Лев Николаевич
1. Война и мир — Толстой Лев Николаевич
```

Проверка в БД:

```text
> docker exec library-pg psql -U postgres -d library_db -c "SELECT * FROM \"Books\";"
 Id |     Title     | AuthorId
----+---------------+----------
  1 | Война и мир   |        1
  2 | Анна Каренина |        1
(2 rows)

> docker exec library-pg psql -U postgres -d library_db -c "SELECT * FROM \"Authors\";"
 Id |        FullName        
----+------------------------
  1 | Толстой Лев Николаевич
(1 row)
```

Данные сохраняются в БД и не пропадают после повторного запуска приложения.

---

## 5. Вторая миграция AddAuthorCountry

### 5.1. Изменение модели и кода

- В `Models/Author.cs` добавлено `public string? Country { get; set; }`.
- В `Data/AppDbContext.cs` в `OnModelCreating` добавлено ограничение `HasMaxLength(100)` для `Country`.
- В `Program.cs` метод `AddAuthor` теперь спрашивает страну (пустой ввод сохраняется как `NULL`), а `ShowCatalog` выводит страну в квадратных скобках.

### 5.2. Создание и применение миграции

```text
> dotnet ef migrations add AddAuthorCountry
Build started...
Build succeeded.
Done. To undo this action, use 'ef migrations remove'
```

Метод `Up()` новой миграции содержит только добавление nullable-колонки:

```csharp
migrationBuilder.AddColumn<string>(
    name: "Country",
    table: "Authors",
    type: "character varying(100)",
    maxLength: 100,
    nullable: true);
```

```text
> dotnet ef database update
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034627_AddAuthorCountry'.
Done.

> dotnet ef migrations list
Build started...
Build succeeded.
20261221034514_InitialCreate
20261221034627_AddAuthorCountry
```

Обе миграции применены, пометки `(Pending)` нет.

### 5.3. Проверка работы приложения и сохранности данных

Добавлен автор «Пушкин Александр Сергеевич» (страна «Россия») и книга «Евгений Онегин».

```text
Ваш выбор: 2. Анна Каренина — Толстой Лев Николаевич [не указана]
1. Война и мир — Толстой Лев Николаевич [не указана]
3. Евгений Онегин — Пушкин Александр Сергеевич [Россия]
```

```text
> docker exec library-pg psql -U postgres -d library_db -c "SELECT * FROM \"Authors\";"
 Id |          FullName          | Country
----+----------------------------+---------
  1 | Толстой Лев Николаевич     | 
  2 | Пушкин Александр Сергеевич | Россия
(2 rows)
```

Чекпоинт выполнен: у первого автора `Country = NULL`, у второго — «Россия»; авторы и книги, созданные до миграции, сохранились.

---

## 6. Откат, повторное применение, SQL-скрипт

### 6.1. Откат до InitialCreate

```text
> dotnet ef database update InitialCreate
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Reverting migration '20261221034627_AddAuthorCountry'.
Done.
```

Колонка `Country` удалена вместе с данными, остальные таблицы и записи не тронуты:

```text
> docker exec library-pg psql -U postgres -d library_db -c "\d \"Authors\""
                                   Table "public.Authors"
  Column  |          Type          | Collation | Nullable |             Default
----------+------------------------+-----------+----------+----------------------------------
 Id       | integer                |           | not null | generated by default as identity
 FullName | character varying(150) |           | not null |
Indexes:
    "PK_Authors" PRIMARY KEY, btree ("Id")
Referenced by:
    TABLE ""Books"" CONSTRAINT "FK_Books_Authors_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "Authors"("Id") ON DELETE CASCADE

> docker exec library-pg psql -U postgres -d library_db -c "SELECT * FROM \"Authors\";"
 Id |          FullName
----+----------------------------
  1 | Толстой Лев Николаевич
  2 | Пушкин Александр Сергеевич
(2 rows)

> docker exec library-pg psql -U postgres -d library_db -c "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\";"
         MigrationId
------------------------------
 20261221034514_InitialCreate
(1 row)
```

### 6.2. Повторное применение

```text
> dotnet ef database update
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034627_AddAuthorCountry'.
Done.
```

Колонка `Country` создана заново; у обоих авторов она `NULL`, так как откат удалил значения безвозвратно.

### 6.3. SQL-скрипт миграций

```text
> dotnet ef migrations script -o migrate.sql
Build started...
Build succeeded.
```

Содержимое `migrate.sql` (после просмотра файл удалён, в репозиторий не входит):

```sql
CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "Authors" (
    "Id" integer GENERATED BY DEFAULT AS IDENTITY,
    "FullName" character varying(150) NOT NULL,
    CONSTRAINT "PK_Authors" PRIMARY KEY ("Id")
);

CREATE TABLE "Books" (
    "Id" integer GENERATED BY DEFAULT AS IDENTITY,
    "Title" character varying(200) NOT NULL,
    "AuthorId" integer NOT NULL,
    CONSTRAINT "PK_Books" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Books_Authors_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "Authors" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_Books_AuthorId" ON "Books" ("AuthorId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261221034514_InitialCreate', '10.0.16');

COMMIT;

START TRANSACTION;
ALTER TABLE "Authors" ADD "Country" character varying(100);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261221034627_AddAuthorCountry', '10.0.16');

COMMIT;
```

### 6.4. Проверка отсутствия неприменённых изменений модели

```text
> dotnet ef migrations has-pending-model-changes
Build started...
Build succeeded.
No changes have been made to the model since the last migration.
```

---

## 7. Самостоятельная часть: год издания книги

### 7.1. Изменения в коде

- В `Models/Book.cs` добавлено свойство `public int Year { get; set; }`.
- В `Program.cs` в `AddBook` добавлен запрос «Год издания» с проверкой: значение должно быть целым числом от 1000 до 2100; при неверном вводе выводится сообщение «Год издания должен быть целым числом от 1000 до 2100.» и книга не добавляется.
- В `ShowCatalog` год выводится рядом с названием: `{book.Title} ({book.Year} г.)`.

### 7.2. Третья миграция AddBookYear

```text
> dotnet ef migrations add AddBookYear
Build started...
Build succeeded.
Done. To undo this action, use 'ef migrations remove'
```

Метод `Up()`:

```csharp
migrationBuilder.AddColumn<int>(
    name: "Year",
    table: "Books",
    type: "integer",
    nullable: false,
    defaultValue: 0);
```

Так как `int` не допускает `NULL`, EF добавил обязательную колонку со значением по умолчанию `0` — иначе PostgreSQL не позволил бы добавить её в уже заполненную таблицу.

```text
> dotnet ef database update
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034702_AddBookYear'.
Done.
```

У старых книг появилось значение `Year = 0`:

```text
> docker exec library-pg psql -U postgres -d library_db -c "SELECT \"Title\", \"Year\" FROM \"Books\";"
     Title      | Year
----------------+------
 Война и мир    |    0
 Анна Каренина  |    0
 Евгений Онегин |    0
(3 rows)
```

### 7.3. Проверка валидации года и добавление новой книги

Сначала введён неверный год `999` — книга не добавлена:

```text
Ваш выбор: 2 - Пушкин Александр Сергеевич
1 - Толстой Лев Николаевич
Id автора: Название книги: Год издания: Год издания должен быть целым числом от 1000 до 2100.
```

Затем добавлена книга «Капитанская дочка» с годом `1836`:

```text
Ваш выбор: 2. Анна Каренина (0 г.) — Толстой Лев Николаевич [не указана]
1. Война и мир (0 г.) — Толстой Лев Николаевич [не указана]
3. Евгений Онегин (0 г.) — Пушкин Александр Сергеевич [не указана]
4. Капитанская дочка (1836 г.) — Пушкин Александр Сергеевич [не указана]
```

```text
> docker exec library-pg psql -U postgres -d library_db -c "SELECT \"Title\", \"Year\" FROM \"Books\";"
       Title       | Year
-------------------+------
 Война и мир       |    0
 Анна Каренина     |    0
 Евгений Онегин    |    0
 Капитанская дочка | 1836
(4 rows)
```

### 7.4. Финальные проверки

```text
> dotnet ef migrations list
Build started...
Build succeeded.
20261221034514_InitialCreate
20261221034627_AddAuthorCountry
20261221034702_AddBookYear

> dotnet ef migrations has-pending-model-changes
Build started...
Build succeeded.
No changes have been made to the model since the last migration.
```

Все три миграции применены (без `(Pending)`), изменений модели без миграции нет.

---

## 8. Ответы на вопросы защиты

**1. Что такое миграция EF Core и чем она отличается от EnsureCreated()?**
Миграция EF Core — это C#-класс с методами `Up()` и `Down()`, который описывает переход схемы базы данных от предыдущей версии к новой и обратно. Миграции хранятся в проекте, применяются по очереди, а сведения о применённых записываются в таблицу `__EFMigrationsHistory`. `EnsureCreated()` только создаёт базу и таблицы по модели, если базы ещё нет; если модель изменилась, он ничего не делает, поэтому схема остаётся старой. `EnsureCreated()` не поддерживает версионирование, изменение существующей схемы и откат, его нельзя сочетать с миграциями.

**2. Где EF Core хранит сведения о применённых миграциях и зачем они нужны?**
В самой базе данных, в таблице `__EFMigrationsHistory` (столбцы `MigrationId`, `ProductVersion`). По ней EF Core определяет, какие миграции уже применены, а какие нужно применить; поэтому повторный `database update` не выполняет уже применённые миграции, а применяет только новые и одинаково в любом окружении.

**3. Что делают методы Up() и Down() в файле миграции?**
`Up()` содержит операции, переводящие БД на схему этой миграции (создание/изменение таблиц, колонок, индексов и т. п.). `Down()` содержит обратные операции, возвращающие схему к состоянию предыдущей миграции. При `dotnet ef database update` выполняются `Up()` всех неприменённых миграций по порядку; при откате до более ранней миграции — `Down()` всех миграций новее указанной.

**4. Что произойдёт с данными таблицы при откате миграции, содержащей AddColumn?**
EF выполнит `Down()`, то есть `DropColumn`: колонка будет удалена вместе со всеми данными, которые в ней хранились. Остальные колонки и строки таблицы сохранятся. В работе после отката `AddAuthorCountry` колонка `Country` исчезла вместе со значением «Россия» у Пушкина; после повторного применения колонка появилась снова, но значения стали `NULL`.

**5. Почему папку Migrations/ хранят в Git вместе с кодом?**
Потому что миграции — часть исходного кода и истории схемы. Другие разработчики, преподаватель и конвейер развёртывания получают те же миграции и применяют те же изменения через `dotnet ef database update`. Если миграции не хранить, у разных окружений схема разойдётся с моделью. Уже применённую миграцию не редактируют — для новых изменений создают новую.

**6. Откуда приложение берёт строку подключения и как переопределить её, не меняя appsettings.json?**
Строка подключения лежит в `appsettings.json` в секции `ConnectionStrings:DefaultConnection`. `AppDbContext.OnConfiguring` читает её через `ConfigurationBuilder` с `SetBasePath(AppContext.BaseDirectory)`, `AddJsonFile("appsettings.json", optional: false)` и `AddEnvironmentVariables()`; поэтому файл копируется в папку сборки. Переопределить строку без правки файла можно переменной окружения `ConnectionStrings__DefaultConnection` (двойное подчёркивание заменяет разделитель `:`), например в PowerShell: `$env:ConnectionStrings__DefaultConnection = "Host=...;Port=..."`. Она добавляется после JSON и перекрывает значение из файла.

**7. Что делает db.Database.Migrate() при старте приложения?**
Находит в сборке миграции, сравнивает их с таблицей `__EFMigrationsHistory` и применяет по порядку все неприменённые (`Up()`), записывая их в историю. Если базы данных нет, EF может создать её; если все миграции уже применены, `Migrate()` ничего не меняет. Так схема автоматически догоняет код приложения.

**8. Что произойдёт, если последнюю миграцию уже применили к БД, а потом вызвать dotnet ef migrations remove?**
Команда откажется удалять миграцию, потому что она уже применена к базе: иначе история БД и снимок модели разошлись бы. Нужно сначала откатить базу до предыдущей миграции (`dotnet ef database update <предыдущая миграция>`), а затем выполнить `dotnet ef migrations remove`.

**9. Почему после добавления Book.Year у старых книг появилось значение 0?**
`Year` — обязательная (non-nullable) колонка `int`, а таблица `Books` уже содержала строки. EF сгенерировал `AddColumn<int>` с `nullable: false` и `defaultValue: 0`, чтобы PostgreSQL смог заполнить новую колонку для существующих строк. Поэтому все старые книги получили `Year = 0`, а новые книги получают введённый год.

**10. Зачем нужен файл AppDbContextModelSnapshot.cs и как он используется при команде migrations add?**
Это снимок текущей модели EF Core (таблицы, колонки, типы, длины, ключи, индексы) на уровне последней миграции. При `dotnet ef migrations add` EF строит текущую модель из кода и сравнивает её со снимком, находит отличия, записывает их в `Up()`/`Down()` новой миграции и обновляет снимок. Без снимка EF не смог бы понять, какие именно изменения нужно включить в новую миграцию.

---

## 9. Самопроверка перед сдачей

- [x] `dotnet ef migrations list` — три миграции: `InitialCreate`, `AddAuthorCountry`, `AddBookYear`, без `(Pending)`.
- [x] `dotnet ef migrations has-pending-model-changes` — «No changes have been made to the model since the last migration.»
- [x] После перезапуска приложения каталог открывается, данные на месте.
- [x] `git status` не показывает `bin/`, `obj/`, `migrate.sql` — они исключены в `.gitignore`.
- [x] `report.md` заполнен, вывод команд на месте.

## Вывод

В ходе работы освоен полный цикл миграций EF Core для PostgreSQL: настройка подключения через `appsettings.json` и переменные окружения, создание и применение миграций, изменение модели без потери данных, откат миграции с потерей данных удалённой колонки, повторное применение, получение SQL-скрипта и контроль отсутствия неприменённых изменений модели. Самостоятельно добавлено поле `Year` с валидацией ввода и третьей миграцией `AddBookYear`.
