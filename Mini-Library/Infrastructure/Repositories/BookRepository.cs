using FileDbKit;
using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Interfaces.Repostitory_contracts;

namespace Mini_Library.Infrastructure.Repositories;

public class BookRepository(FileDbContext context, FileDbSet<Book> set) : Repository<Book>(context, set), IBookRepository
{
    public List<Book> SearchByTitle(string title) =>
        Set.Where(book => book.Title.Contains(title, StringComparison.OrdinalIgnoreCase)).ToList();
}