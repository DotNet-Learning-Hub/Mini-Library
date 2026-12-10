using FileDbKit;
using Mini_Library.CustomeExceptions;
using Mini_Library.Domain.Interfaces;
using Mini_Library.Domain.Interfaces.Repostitory_contracts;

namespace Mini_Library.Infrastructure.Repositories;

public class Repository<T>(FileDbContext context, FileDbSet<T> set) : IRepository<T> where T : class, IEntity
{
    protected readonly FileDbSet<T> Set = set;

    public T? GetById(Guid id) => id == Guid.Empty ? null : Set.Find(id);

    public List<T> GetAll() => Set.ToList();

    public void Add(T entity)
    {
        if (entity.Id == Guid.Empty)
            throw new RepositorException("The ID cannot be empty.");

        if (GetById(entity.Id) != null)
            throw new DuplicateEntityException(typeof(T).Name, entity.Id);

        context.Persist(() => Set.Add(entity));
    }

    public void Update(T entity)
    {
        if (GetById(entity.Id) == null)
            throw new RepositorException($"No {typeof(T).Name} found with ID {entity.Id}.");

        context.Persist(() => Set.Update(entity));
    }

    public void Remove(Guid id)
    {
        if (GetById(id) == null)
            throw new RepositorException($"No {typeof(T).Name} found with ID {id}.");

        context.Persist(() => Set.Remove(id));
    }
}
