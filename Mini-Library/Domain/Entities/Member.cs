using Mini_Library.Domain.Interfaces;

namespace Mini_Library.Domain.Entities;

public class Member : IEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FullName { get; init; } = "";
    public string PhoneNumber { get; init; } = "";
}