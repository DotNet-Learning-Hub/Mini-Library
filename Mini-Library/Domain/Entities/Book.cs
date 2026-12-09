using Mini_Library.Domain.Enums;
using Mini_Library.Domain.Interfaces;

namespace Mini_Library.Domain.Entities;

public class Book : IEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Title { get; init; } = "";
    public string Author { get; init; } = "";
    public BookCategory Category { get; init; }

}
