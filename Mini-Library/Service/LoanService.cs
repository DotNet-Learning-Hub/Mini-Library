using Mini_Library.common;
using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Interfaces.Repostitory_contracts;

namespace Mini_Library.Services;

public class LoanService(IBookRepository books, IRepository<Member> members, ILoanRepository loans)
{
    public const int MaximumLoanDays = 14;
    private const decimal DailyLateFee = 5_000;

    public List<Member> GetMembers() => members.GetAll().OrderBy(member => member.FullName).ToList();

    public List<Loan> GetActiveLoans() => loans.GetActiveLoans();

    public List<Loan> GetMemberHistory(Guid memberId) =>
        loans.GetByMember(memberId).OrderByDescending(loan => loan.BorrowedAt).ToList();

    public string GetBookTitle(Loan loan) => books.GetById(loan.BookId)?.Title ?? "Unknown book";

    public string GetMemberName(Loan loan) => members.GetById(loan.MemberId)?.FullName ?? "Unknown member";

    public Result<Loan> Borrow(Guid bookId, Guid memberId, int days)
    {
        if (days < 1 || days > MaximumLoanDays)
            return Result<Loan>.Failure($"Choose between 1 and {MaximumLoanDays} loan days.");

        if (books.GetById(bookId) == null)
            return Result<Loan>.Failure("Book not found.");

        if (members.GetById(memberId) == null)
            return Result<Loan>.Failure("Member not found.");

        if (loans.GetActiveLoans().Any(loan => loan.BookId == bookId))
            return Result<Loan>.Failure("This book is already borrowed.");

        DateTime now = DateTime.Now;
        var loan = new Loan(bookId, memberId, now, now.Date.AddDays(days), DailyLateFee);
        loans.Add(loan);
        return Result<Loan>.Success(loan);
    }

    public Result<Loan> Return(Guid loanId)
    {
        var loan = loans.GetById(loanId);
        if (loan == null)
            return Result<Loan>.Failure("Loan not found.");

        if (!loan.Return(DateTime.Now))
            return Result<Loan>.Failure("This loan cannot be returned today.");

        loans.Update(loan);
        return Result<Loan>.Success(loan);
    }
}
