using Mini_Library.Domain.Enums;
using Mini_Library.Domain.Interfaces;

namespace Mini_Library.Domain.Entities;

public class Loan : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookId { get;  }
    public Guid MemberId { get;  }
    public DateTime BorrowedAt { get;  }
    public DateTime DueAt { get;  }
    public DateTime? ReturnedAt { get; private set; }
    public decimal DailyLateFee { get;}
    public decimal LateFee { get; set; }
    public LoanStatus LoanStatus => ReturnedAt.HasValue ? LoanStatus.Returned : LoanStatus.Active;


    public Loan(Guid bookId, Guid memberId, DateTime borrowedAt, DateTime dueAt,
        decimal dailyLateFee, DateTime? returnedAt = null, decimal lateFee = 0)
    {
        BookId = bookId;
        MemberId = memberId;
        BorrowedAt = borrowedAt;
        DueAt = dueAt;
        DailyLateFee = dailyLateFee;
        ReturnedAt = returnedAt;
        LateFee = lateFee;
    }

    public bool IsOverdue(DateTime date) => !ReturnedAt.HasValue && DueAt.Date < date.Date;

    public decimal GetLateFee(DateTime date)
    {
        if (ReturnedAt.HasValue)
            return LateFee;

        int lateDays = Math.Max(0, (date.Date - DueAt.Date).Days);
        return lateDays * DailyLateFee;
    }

    public bool Return(DateTime date)
    {
        if (ReturnedAt.HasValue || date < BorrowedAt) return false;
        LateFee = GetLateFee(date);
        ReturnedAt = date;
        return true;
    }



}