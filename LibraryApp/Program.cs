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
        Console.WriteLine($"{book.Id}. {book.Title} ({book.Year} г.) — {book.Author?.FullName} [{book.Author?.Country ?? "не указана"}]");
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

    Console.Write("Год издания: ");
    if (!int.TryParse(Console.ReadLine(), out var year) || year < 1000 || year > 2100)
    {
        Console.WriteLine("Год издания должен быть целым числом от 1000 до 2100.");
        return;
    }

    db.Books.Add(new Book { Title = title, Year = year, AuthorId = authorId });
    db.SaveChanges();
    Console.WriteLine("Книга добавлена.");
}
