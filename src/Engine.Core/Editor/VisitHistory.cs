namespace Engine.Core.Editor;

/// <summary>The order things were looked at in, as in a web browser, to go back and forward through.</summary>
public sealed class VisitHistory<T> where T : class
{
    private const int MostKept = 100;

    private readonly List<T> _visits = [];
    private int _at = -1;

    public T? Current => _at < 0 ? null : _visits[_at];

    public bool CanGoBack => _at > 0;

    public bool CanGoForward => _at < _visits.Count - 1;

    /// <summary>Notes that something is being looked at. Does nothing if it already was. Whatever was forward of here is forgotten.</summary>
    public void Visit(T item)
    {
        if (item == Current)
        {
            return;
        }

        _visits.RemoveRange(_at + 1, _visits.Count - _at - 1);
        _visits.Add(item);
        if (_visits.Count > MostKept)
        {
            _visits.RemoveAt(0);
        }

        _at = _visits.Count - 1;
    }

    /// <summary>Goes back one, if there is anywhere to go, and gives what is there.</summary>
    public T? GoBack() => CanGoBack ? _visits[--_at] : null;

    public T? GoForward() => CanGoForward ? _visits[++_at] : null;

    /// <summary>The last few things looked at, newest first, each of them once.</summary>
    public IEnumerable<T> FindRecent(int count) => _visits.AsEnumerable().Reverse().Distinct().Take(count);

    /// <summary>Forgets something that is gone, however often it was looked at.</summary>
    public void Forget(T item)
    {
        for (int i = _visits.Count - 1; i >= 0; i--)
        {
            if (_visits[i] == item)
            {
                _visits.RemoveAt(i);
                _at -= i <= _at ? 1 : 0;
            }
        }

        // What is left on either side of it may now be the same thing twice in a row.
        for (int i = _visits.Count - 1; i > 0; i--)
        {
            if (_visits[i] == _visits[i - 1])
            {
                _visits.RemoveAt(i);
                _at -= i <= _at ? 1 : 0;
            }
        }

        _at = _visits.Count == 0 ? -1 : Math.Max(_at, 0);
    }
}
