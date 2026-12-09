using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Enums;

namespace Mini_Library.Infrustructure.Persintent;
public static class SeedData
{
    // Fixed IDs make this idempotent even if the first startup is interrupted.
    public static void Initialize(LibraryContext context)
    {
        Book[] books =
        [
            new() { Id = Guid.Parse("10000000-0000-0000-0000-000000000001"), Title = "Clean Code", Author = "Robert Martin", Category = BookCategory.Programming },
            new() { Id = Guid.Parse("10000000-0000-0000-0000-000000000002"), Title = "The Pragmatic Programmer", Author = "Hunt and Thomas", Category = BookCategory.Programming },
            new() { Id = Guid.Parse("10000000-0000-0000-0000-000000000003"), Title = "The Little Prince", Author = "Saint-Exupery", Category = BookCategory.Literature },
            new() { Id = Guid.Parse("10000000-0000-0000-0000-000000000004"), Title = "Cosmos", Author = "Carl Sagan", Category = BookCategory.Science }
        ];

        Member[] members =
        [
            new() { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), FullName = "Ali Ahmadi", PhoneNumber = "09000000001" },
            new() { Id = Guid.Parse("20000000-0000-0000-0000-000000000002"), FullName = "Sara Karimi", PhoneNumber = "09000000002" }
        ];

        foreach (var book in books) if (context.Books.Find(book.Id) == null) context.Books.Add(book);
        foreach (var member in members) if (context.Members.Find(member.Id) == null) context.Members.Add(member);
        // A deliberately overdue loan makes return/fine/report visible immediately.
        Guid loanId = Guid.Parse("30000000-0000-0000-0000-000000000001");
        if (context.Loans.Find(loanId) == null)
        {
            var loan = new Loan(books[3].Id, members[0].Id, DateTime.Today.AddDays(-10),
                DateTime.Today.AddDays(-3), 5000) { Id = loanId };
            context.Loans.Add(loan);
        }
        context.SaveChanges();
    }
}
