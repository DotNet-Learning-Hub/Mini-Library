using System.Text.Json;
using FileDbKit;
using Mini_Library.Domain.Entities;

namespace Mini_Library.Infrustructure.Persintent;

public class LibraryContext : FileDbContext
{

    public FileDbSet<Book> Books { get; }
    public FileDbSet<Member> Members { get; }
    public FileDbSet<Loan> Loans { get; }
    public FileDbSet<LibraryReport> Reports { get; }
    public LibraryContext(string path) : base(path)
    {
        Books = Set<Book>("books");
        Members = Set<Member>("members");
        Loans = Set<Loan>("loans");
        Reports = Set<LibraryReport>("reports");
    }
}