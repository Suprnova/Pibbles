namespace Pibbles.Syntax;

/// <summary>
/// Lists the parser builds a node's children in. The tree keeps the children as an array of their exact length, and the
/// list goes back for the next node, so a node with no child or one child costs no list of its own.
/// </summary>
internal sealed class ListPool<T>
{
    private readonly Stack<List<T>> free = new();

    /// <summary>Returns an empty list to build in.</summary>
    public List<T> Rent() => free.TryPop(out List<T>? list) ? list : [];

    /// <summary>Copies <paramref name="list"/>'s items into an array of their exact length, and takes the list back.</summary>
    public T[] ToArray(List<T> list)
    {
        T[] items = list.ToArray();
        list.Clear();
        free.Push(list);
        return items;
    }
}
