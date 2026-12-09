using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Enums;
using Mini_Library.Domain.Interfaces.Repostitory_contracts;

namespace Mini_Library.Services;

public class BookService(IBookRepository books, ILoanRepository loans)
{
    public List<Book> GetBooks() => books.GetAll();

    public List<Book> SearchByTitle(string title) => books.SearchByTitle(title);

    public HashSet<Guid> GetBorrowedBookIds() =>
        loans.GetActiveLoans().Select(loan => loan.BookId).ToHashSet();

    public List<Book> GetAvailableBooks()
    {
        var borrowedBookIds = GetBorrowedBookIds();
        return books.GetAll()
            .Where(book => !borrowedBookIds.Contains(book.Id))
            .OrderBy(book => book.Title)
            .ToList();
    }

    public void AddBook(string title, string author, BookCategory category)
    {
        books.Add(new Book { Title = title, Author = author, Category = category });
    }
}
