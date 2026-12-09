using FileDbKit;
using Mini_Library.Domain.Entities;
using Mini_Library.Domain.Enums;
using Mini_Library.Domain.Interfaces.Repostitory_contracts;

namespace Mini_Library.Infrustructure.Repositories;

public class LoanRepository(FileDbContext context, FileDbSet<Loan> set) : Repository<Loan>(context, set), ILoanRepository
{
    public List<Loan> GetByMember(Guid memberId) => Set.Where(loan => loan.MemberId == memberId).ToList();

    public List<Loan> GetActiveLoans() => Set.Where(loan => loan.LoanStatus == LoanStatus.Active).ToList();
}
