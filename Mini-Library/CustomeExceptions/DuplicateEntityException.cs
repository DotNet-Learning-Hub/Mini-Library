namespace Mini_Library.CustomeExceptions;

public class DuplicateEntityException(string enitiyname, Guid id) : RepositorException($"{enitiyname} with id: {id} already exist")
{
    
}