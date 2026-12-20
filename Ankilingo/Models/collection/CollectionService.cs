namespace Ankilingo.Models.collection;

public class CollectionService
{
    private readonly Collection _collection;

    public CollectionService() : this(new Collection())
    {
    }

    public CollectionService(Collection collection)
    {
        _collection = collection;
    }

    public Collection LoadCollection()
    {
        return _collection;
    }
}
