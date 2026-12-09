using Mini_Library.Domain.Interfaces;

namespace Mini_Library.Domain.Entities;

public class LibraryReport: IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int TotalBooks { get; set; }
    public int TotalMembers { get; set; }
    public int AvailableBooks { get; set; }
    public int ActiveLoans { get; set; }
    public int ReturnedLoans { get; set; }
    public decimal TotalLateFee { get; set; }
    public int OverdueLoan { get; set; }

}