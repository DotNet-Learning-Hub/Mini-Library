using Mini_Library.Domain.Entities;

namespace Mini_Library.Domain.Interfaces.Repostitory_contracts;

public interface ILoanRepository : IRepository<Loan>
{
    List<Loan> GetByMember(Guid memberID);
    List<Loan> GetActiveLoans();

}