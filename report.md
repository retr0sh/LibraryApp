# Лабораторная работа «Миграции EF Core»

- ФИО:
- Группа:
- Предметная область: «Библиотека»

## Среда

- ОС: Windows 11
- `dotnet --version`: 10.0.405
- `dotnet ef --version`: Entity Framework Core .NET Command-line Tools 10.0.16
- PostgreSQL: 17 в Docker (контейнер `library-pg`), порт 5433 (порт 5432 занят системным PostgreSQL 18)
- `dotnet list package`:

```text
Проект "LibraryApp" содержит следующие ссылки на пакеты
   [net10.0]: 
   Пакет верхнего уровня                                          Запрошено   Разрешено
   > Microsoft.EntityFrameworkCore.Design                         10.0.16     10.0.16  
   > Microsoft.Extensions.Configuration.EnvironmentVariables      10.0.16     10.0.16  
   > Microsoft.Extensions.Configuration.Json                      10.0.16     10.0.16  
   > Npgsql.EntityFrameworkCore.PostgreSQL                        10.0.4      10.0.4   
```

## 1. Первая миграция

Вывод `dotnet ef migrations add InitialCreate`:

```text
Build started...
Build succeeded.
Done. To undo this action, use 'ef migrations remove'
```

Фрагмент `Up()` из `20261221034514_InitialCreate.cs`:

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

Вывод `dotnet ef database update`:

```text
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034514_InitialCreate'.
Done.
```

Вывод `\dt` и `SELECT * FROM "__EFMigrationsHistory";`:

```text
                 List of relations
 Schema |         Name          | Type  |  Owner   
--------+-----------------------+-------+----------
 public | Authors               | table | postgres
 public | Books                 | table | postgres
 public | __EFMigrationsHistory | table | postgres
(3 rows)

         MigrationId          | ProductVersion 
------------------------------+----------------
 20261221034514_InitialCreate | 10.0.16
(1 row)
```

## 2. Работа приложения

Вывод каталога после добавления автора и двух книг:

```text
2. Анна Каренина — Толстой Лев Николаевич
1. Война и мир — Толстой Лев Николаевич
```

Вывод `SELECT * FROM "Books";`:

```text
 Id |     Title     | AuthorId 
----+---------------+----------
  1 | Война и мир   |        1
  2 | Анна Каренина |        1
(2 rows)
```

## 3. Вторая миграция

Что изменили в модели: в класс `Author` добавлено необязательное свойство `Country` (`string?`), в `OnModelCreating` для него задана максимальная длина 100; `AddAuthor` теперь запрашивает страну, а `ShowCatalog` выводит её в квадратных скобках.

Вывод `dotnet ef migrations add AddAuthorCountry`:

```text
Build started...
Build succeeded.
Done. To undo this action, use 'ef migrations remove'
```

Фрагмент `AddColumn` из `Up()`:

```csharp
migrationBuilder.AddColumn<string>(
    name: "Country",
    table: "Authors",
    type: "character varying(100)",
    maxLength: 100,
    nullable: true);
```

Вывод `dotnet ef database update`:

```text
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034627_AddAuthorCountry'.
Done.
```

Вывод `SELECT * FROM "Authors";`:

```text
 Id |          FullName          | Country 
----+----------------------------+---------
  1 | Толстой Лев Николаевич     | 
  2 | Пушкин Александр Сергеевич | Россия
(2 rows)
```

## 4. Откат

Вывод `dotnet ef database update InitialCreate`:

```text
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Reverting migration '20261221034627_AddAuthorCountry'.
Done.
```

Вывод `\d "Authors"`:

```text
                                   Table "public.Authors"
  Column  |          Type          | Collation | Nullable |             Default              
----------+------------------------+-----------+----------+----------------------------------
 Id       | integer                |           | not null | generated by default as identity
 FullName | character varying(150) |           | not null | 
Indexes:
    "PK_Authors" PRIMARY KEY, btree ("Id")
Referenced by:
    TABLE ""Books"" CONSTRAINT "FK_Books_Authors_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "Authors"("Id") ON DELETE CASCADE
```

Колонка `Country` удалена вместе с данными (страна у Пушкина пропала), остальные таблицы и записи сохранились.

Вывод повторного `dotnet ef database update`:

```text
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034627_AddAuthorCountry'.
Done.
```

## 5. Год издания (самостоятельная часть)

В класс `Book` добавлено свойство `Year` типа `int`; в `AddBook` добавлен ввод года с проверкой диапазона 1000–2100 (при неверном вводе книга не добавляется), в `ShowCatalog` год выводится рядом с названием.

Вывод `dotnet ef migrations add AddBookYear`:

```text
Build started...
Build succeeded.
Done. To undo this action, use 'ef migrations remove'
```

Вывод `dotnet ef database update`:

```text
Build started...
Build succeeded.
Acquiring an exclusive lock for migration application. See https://aka.ms/efcore-docs-migrations-lock for more information if this takes too long.
Applying migration '20261221034702_AddBookYear'.
Done.
```

Вывод `SELECT "Title", "Year" FROM "Books";`:

```text
       Title       | Year 
-------------------+------
 Война и мир       |    0
 Анна Каренина     |    0
 Евгений Онегин    |    0
 Капитанская дочка | 1836
(4 rows)
```

## Вывод

Миграции хранят историю изменений схемы в исходном коде и применяются по очереди с записью в `__EFMigrationsHistory`, тогда как `EnsureCreated()` только создаёт базу по модели и не умеет обновлять уже существующую схему. При откате миграции выполняется её метод `Down()`, поэтому удалённая колонка исчезает вместе со своими данными (остальные данные таблицы сохраняются). Папку `Migrations/` коммитят в Git, чтобы у всех разработчиков и преподавателя схема базы данных обновлялась одинаково.

## Ответы на вопросы защиты

1. **Что такое миграция EF Core и чем она отличается от `EnsureCreated()`?**
   Миграция — это C#-класс с методами `Up()` и `Down()`, описывающий переход схемы БД между версиями. Миграции применяются последовательно и версионируются. `EnsureCreated()` лишь создаёт базу и таблицы по модели, если базы ещё нет, и ничего не делает при изменении модели; он не поддерживает обновление существующей схемы и откат.

2. **Где EF Core хранит сведения о применённых миграциях и зачем они нужны?**
   В таблице `__EFMigrationsHistory` в самой базе данных (столбцы `MigrationId`, `ProductVersion`). По ней EF определяет, какие миграции уже применены, чтобы не выполнять их повторно и применять только новые.

3. **Что делают методы `Up()` и `Down()` в файле миграции?**
   `Up()` переводит БД на схему этой миграции (создаёт/изменяет таблицы, колонки, индексы). `Down()` выполняет обратные операции и возвращает схему к состоянию предыдущей миграции.

4. **Что произойдёт с данными таблицы при откате миграции, содержащей `AddColumn`?**
   `Down()` выполнит `DropColumn`: колонка будет удалена вместе со всеми данными, которые в ней хранились. Остальные колонки и строки таблицы не пострадают.

5. **Почему папку `Migrations/` хранят в Git вместе с кодом?**
   Миграции — часть исходного кода и истории схемы. По ним другие разработчики и преподаватель применяют те же изменения через `dotnet ef database update`, поэтому схема у всех остаётся одинаковой.

6. **Откуда приложение берёт строку подключения и как переопределить её, не меняя `appsettings.json`?**
   Из `appsettings.json`, секция `ConnectionStrings:DefaultConnection`; файл читается через `ConfigurationBuilder` с путём `AppContext.BaseDirectory` и копируется в папку сборки. Переопределить строку можно переменной окружения `ConnectionStrings__DefaultConnection` (двойное подчёркивание заменяет `:`), её подхватывает `AddEnvironmentVariables()` и перекрывает значение из файла.

7. **Что делает `db.Database.Migrate()` при старте приложения?**
   Находит неприменённые миграции и применяет их по порядку (`Up()`), записывая имена в `__EFMigrationsHistory`; при необходимости создаёт базу. Если все миграции уже применены, ничего не меняет.

8. **Что произойдёт, если последнюю миграцию уже применили к БД, а потом вызвать `dotnet ef migrations remove`?**
   Команда откажется удалять миграцию, так как она уже применена к базе. Сначала нужно откатить базу до предыдущей миграции (`dotnet ef database update <предыдущая миграция>`), затем выполнить `remove`.

9. **Почему после добавления `Book.Year` у старых книг появилось значение `0`?**
   `Year` — обязательная колонка `int` (`nullable: false`), а таблица `Books` уже содержала строки. EF добавил колонку с `defaultValue: 0`, и PostgreSQL заполнил её значением по умолчанию для существующих записей.

10. **Зачем нужен файл `AppDbContextModelSnapshot.cs` и как он используется при команде `migrations add`?**
    Это снимок модели на уровне последней миграции. При `migrations add` EF сравнивает с ним текущую модель, находит отличия, формирует `Up()`/`Down()` новой миграции и обновляет снимок.
