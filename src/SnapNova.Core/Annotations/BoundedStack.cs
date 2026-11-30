namespace SnapNova.Core.Annotations;

/// <summary>Stack with a maximum size: pushing beyond it drops the oldest entry (undo history of the editor).</summary>
public sealed class BoundedStack<T>(int capacity)
{
    private readonly LinkedList<T> _items = new();

    public int Capacity { get; } = Math.Max(1, capacity);

    public int Count => _items.Count;

    public void Push(T item)
    {
        _items.AddLast(item);
        while (_items.Count > Capacity)
        {
            _items.RemoveFirst();
        }
    }

    public T Pop()
    {
        var last = _items.Last ?? throw new InvalidOperationException("The stack is empty.");
        _items.RemoveLast();
        return last.Value;
    }

    public void Clear() => _items.Clear();
}
