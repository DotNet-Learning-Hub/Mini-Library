using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Interfaces.Repostitory_contracts;

namespace Mini_Library.Services;

public class ReportService(
    IBookRepository books,
    IRepository<Member> members,
    ILoanRepository loans,
    IRepository<LibraryReport> reports)
{
    public LibraryReport SaveReport()
    {
        DateTime now = DateTime.Now;
        var allBooks = books.GetAll();
        var report = new LibraryReport
        {
            CreatedAt = now,
            TotalBooks = allBooks.Count,
            TotalMembers = members.GetAll().Count
        };

        var borrowedBookIds = new HashSet<Guid>();

        foreach (var loan in loans.GetAll())
        {
            report.TotalLateFee += loan.GetLateFee(now);

            if (loan.ReturnedAt.HasValue)
            {
                report.ReturnedLoans++;
                continue;
            }

            report.ActiveLoans++;
            borrowedBookIds.Add(loan.BookId);
            if (loan.IsOverdue(now))
                report.OverdueLoan++;
        }

        report.AvailableBooks = allBooks.Count(book => !borrowedBookIds.Contains(book.Id));
        reports.Add(report);
        return report;
    }

    public List<LibraryReport> GetHistory() =>
        reports.GetAll().OrderByDescending(report => report.CreatedAt).ToList();
}
