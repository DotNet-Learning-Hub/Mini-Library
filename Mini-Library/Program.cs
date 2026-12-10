using FileDbKit;
using Mini_Library.CustomeExceptions;
using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Enums;
using Mini_Library.Infrastructure.Persintent;
using Mini_Library.Infrastructure.Repositories;
using Mini_Library.Services;

try
{
    var database = new LibraryContext(Path.Combine(AppContext.BaseDirectory, "DataBase"));
    SeedData.Initialize(database);

    var books = new BookRepository(database, database.Books);
    var members = new Repository<Member>(database, database.Members);
    var loans = new LoanRepository(database, database.Loans);
    var reports = new Repository<LibraryReport>(database, database.Reports);

    var bookService = new BookService(books, loans);
    var loanService = new LoanService(books, members, loans);
    var reportService = new ReportService(books, members, loans, reports);

    while (true)
    {
        int choice = ConsoleKit.Menu("Mini Library",
            "View books", "Search books", "Add book", "Borrow book",
            "Return book", "Member loan history", "Save library report",
            "View saved reports", "Exit");

        if (choice == 9)
            break;

        try
        {
            switch (choice)
            {
                case 1:
                    ShowBooks(bookService.GetBooks());
                    break;
                case 2:
                    string title = ConsoleKit.ReadText("Title to search for:");
                    ShowBooks(bookService.SearchByTitle(title));
                    break;
                case 3:
                    AddBook();
                    break;
                case 4:
                    BorrowBook();
                    break;
                case 5:
                    ReturnBook();
                    break;
                case 6:
                    ShowMemberHistory();
                    break;
                case 7:
                    SaveReport();
                    break;
                case 8:
                    ShowReportHistory();
                    break;
            }
        }
        catch (FileDbException error)
        {
            ConsoleKit.Error(error.Message);
        }
        catch (RepositorException error)
        {
            ConsoleKit.Error(error.Message);
        }

        ConsoleKit.Pause();
    }

    void ShowBooks(List<Book> items)
    {
        if (items.Count == 0)
        {
            ConsoleKit.Info("No books found.");
            return;
        }

        var borrowedBookIds = bookService.GetBorrowedBookIds();
        var rows = new List<object?[]>();

        foreach (var book in items.OrderBy(book => book.Title))
        {
            string availability = borrowedBookIds.Contains(book.Id) ? "Borrowed" : "Available";
            rows.Add([book.Title, book.Author, book.Category, availability]);
        }

        ConsoleKit.Table(["Title", "Author", "Category", "Availability"], rows.ToArray());
    }

    void AddBook()
    {
        string title = ConsoleKit.ReadText("Title:");
        string author = ConsoleKit.ReadText("Author:");
        var categories = Enum.GetValues<BookCategory>();
        int choice = ConsoleKit.Menu("Category", Enum.GetNames<BookCategory>());

        bookService.AddBook(title, author, categories[choice - 1]);
        ConsoleKit.Success("Book added.");
    }

    void BorrowBook()
    {
        var availableBooks = bookService.GetAvailableBooks();

        if (availableBooks.Count == 0)
        {
            ConsoleKit.Info("No books are available.");
            return;
        }

        var labels = new List<string>();
        foreach (var book in availableBooks)
            labels.Add($"{book.Title} by {book.Author}");

        labels.Add("Back");
        int choice = ConsoleKit.Menu("Choose a book", labels.ToArray());
        if (choice == labels.Count)
            return;

        var bookToBorrow = availableBooks[choice - 1];
        var member = ChooseMember();
        if (member == null)
            return;

        int days = ConsoleKit.ReadInt($"Loan days (1–{LoanService.MaximumLoanDays}):", 1, LoanService.MaximumLoanDays);
        var result = loanService.Borrow(bookToBorrow.Id, member.Id, days);
        if (result.Data is Loan savedLoan)
            ConsoleKit.Success($"Book borrowed. Due on {savedLoan.DueAt:yyyy-MM-dd}.");
        else
            ConsoleKit.Warning(result.Message ?? "Could not borrow the book.");
    }

    void ReturnBook()
    {
        var activeLoans = loanService.GetActiveLoans();
        if (activeLoans.Count == 0)
        {
            ConsoleKit.Info("No active loans.");
            return;
        }

        var labels = new List<string>();
        foreach (var loan in activeLoans)
            labels.Add($"{loanService.GetBookTitle(loan)} / {loanService.GetMemberName(loan)} / due {loan.DueAt:yyyy-MM-dd}");

        labels.Add("Back");
        int choice = ConsoleKit.Menu("Choose a loan", labels.ToArray());
        if (choice == labels.Count)
            return;

        var result = loanService.Return(activeLoans[choice - 1].Id);
        if (result.Data is Loan savedLoan)
            ConsoleKit.Success($"Book returned. Late fee: {savedLoan.LateFee:N0} Toman.");
        else
            ConsoleKit.Warning(result.Message ?? "Could not return the book.");
    }

    Member? ChooseMember()
    {
        var allMembers = loanService.GetMembers();
        if (allMembers.Count == 0)
        {
            ConsoleKit.Info("No members found.");
            return null;
        }

        var labels = new List<string>();
        foreach (var member in allMembers)
            labels.Add(member.FullName);

        labels.Add("Back");
        int choice = ConsoleKit.Menu("Choose a member", labels.ToArray());
        if (choice == labels.Count)
            return null;

        return allMembers[choice - 1];
    }

    void ShowMemberHistory()
    {
        var member = ChooseMember();
        if (member == null)
            return;

        var history = loanService.GetMemberHistory(member.Id);
        if (history.Count == 0)
        {
            ConsoleKit.Info("This member has no loans.");
            return;
        }

        DateTime today = DateTime.Today;
        var rows = new List<object?[]>();
        foreach (var loan in history)
        {
            string status = loan.LoanStatus.ToString();
            if (loan.IsOverdue(today))
                status = "Overdue";

            rows.Add([loanService.GetBookTitle(loan), loan.BorrowedAt.ToString("yyyy-MM-dd"),
                loan.DueAt.ToString("yyyy-MM-dd"), status, loan.GetLateFee(today).ToString("N0")]);
        }

        ConsoleKit.Table(["Book", "Borrowed", "Due", "Status", "Fee (Toman)"], rows.ToArray());
    }

    void SaveReport()
    {
        var report = reportService.SaveReport();
        ConsoleKit.Success("Report saved.");
        ShowReport(report);
    }

    void ShowReportHistory()
    {
        var history = reportService.GetHistory();
        if (history.Count == 0)
        {
            ConsoleKit.Info("No saved reports.");
            return;
        }

        foreach (var report in history)
            ShowReport(report);
    }

}
catch (EndOfStreamException)
{
    // End the session when the input stream closes.
}
catch (FileDbException error)
{
    ConsoleKit.Error(error.Message);
    Environment.ExitCode = 1;
}
catch (IOException error)
{
    ConsoleKit.Error(error.Message);
    Environment.ExitCode = 1;
}
catch (UnauthorizedAccessException error)
{
    ConsoleKit.Error(error.Message);
    Environment.ExitCode = 1;
}

static void ShowReport(LibraryReport report)
{
    ConsoleKit.Title($"Library report | {report.CreatedAt:g}");
    ConsoleKit.Table(["Metric", "Value"],
        ["Total books", report.TotalBooks],
        ["Available books", report.AvailableBooks],
        ["Members", report.TotalMembers],
        ["Active loans", report.ActiveLoans],
        ["Overdue loans", report.OverdueLoan],
        ["Returned loans", report.ReturnedLoans],
        ["Assessed late fees (Toman)", report.TotalLateFee.ToString("N0")]);
}
