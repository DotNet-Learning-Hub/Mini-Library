namespace Mini_Library.Domain.Interfaces.Repostitory_contracts;

public interface IRepository<T> where T : class, IEntity
{
    T? GetById(Guid id);
    List<T> GetAll();
    void Add(T entity);
    void Update(T entity);
    void Remove(Guid id);
}