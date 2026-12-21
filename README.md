# Лабораторная работа. Миграции EF Core: версионирование схемы базы данных PostgreSQL

Дисциплина: C#. Стек: .NET 10, EF Core 10, Npgsql.EntityFrameworkCore.PostgreSQL 10, PostgreSQL 17 в Docker, локальный `dotnet-ef` 10.0.16, Git.

## Состав репозитория

- `LibraryApp/` — консольное приложение «Библиотека»:
  - `Models/Author.cs`, `Models/Book.cs` — сущности;
  - `Data/AppDbContext.cs` — контекст и конфигурация подключения;
  - `appsettings.json` — строка подключения `DefaultConnection`;
  - `Migrations/` — три миграции: `InitialCreate`, `AddAuthorCountry`, `AddBookYear`;
  - `.config/dotnet-tools.json` — локальный инструмент `dotnet-ef` 10.0.16.
- `report.md` — отчёт по лабораторной работе.
- `.gitignore` — исключения для Git (`bin/`, `obj/`, `migrate.sql`).

## Задание

Разработать консольное приложение «Библиотека» с двумя связанными таблицами (`Authors`, `Books`), строкой подключения из `appsettings.json` и полным циклом миграций: создание → применение → изменение модели → вторая миграция → откат → повторное применение → третья миграция с годом издания книги.

## Быстрый запуск

```bash
docker run --name library-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=library_db -p 5433:5432 -d postgres:17
cd LibraryApp
dotnet tool restore
dotnet run
```
