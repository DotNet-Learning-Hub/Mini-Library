using Mini_Library.Domain.Entities;

namespace Mini_Library.Domain.Interfaces.Repostitory_contracts;

public interface IBookRepository : IRepository<Book>
{
    List<Book> SearchByTitle(string title);
}