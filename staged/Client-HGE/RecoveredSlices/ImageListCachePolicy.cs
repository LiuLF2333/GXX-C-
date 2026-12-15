namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Host adapter for one TGameImages-like archive. Locking, timestamps and actual
/// texture/bitmap release stay with the underlying library implementation.
/// </summary>
public interface IImageCacheLibrary
{
    bool Initialized { get; }
    void ClearCache();
    void FreeOldMemorys();
    object? GetCachedImage(int imageIndex, ref int offsetX, ref int offsetY);
}

/// <summary>Adapter for a derived Delphi TImageList.IndexOf virtual lookup.</summary>
public interface IImageListIndexResolver
{
    IImageCacheLibrary? IndexOf(int index);
}

/// <summary>
/// Aggregate cache policy from MShare.TImageList. Clear/free walk the backing array
/// in slot order and visit each initialized reference, including repeated references.
/// Cached-image lookup deliberately resolves Indexs[0] and passes the requested image
/// index through to that library. The host owns each library's actual native cleanup.
/// </summary>
public sealed class ImageListCachePolicy
{
    private readonly List<IImageCacheLibrary?> _images;
    private readonly IImageListIndexResolver _indexResolver;

    public ImageListCachePolicy(
        IEnumerable<IImageCacheLibrary?> images,
        IImageListIndexResolver indexResolver)
    {
        ArgumentNullException.ThrowIfNull(images);
        _indexResolver = indexResolver ?? throw new ArgumentNullException(nameof(indexResolver));
        _images = images.ToList();
    }

    public int Count => _images.Count;

    public IImageCacheLibrary? GetSlot(int index) =>
        (uint)index < (uint)_images.Count ? _images[index] : null;

    /// <summary>Matches TImageList.SetIndex: assignments outside the current range are ignored.</summary>
    public void SetSlot(int index, IImageCacheLibrary? library)
    {
        if ((uint)index < (uint)_images.Count)
            _images[index] = library;
    }

    public void FreeOldMemorys()
    {
        int count = _images.Count; // Delphi's for-loop evaluates Length once.
        for (int index = 0; index < count; index++)
        {
            IImageCacheLibrary? library = _images[index];
            if (library is { Initialized: true })
                library.FreeOldMemorys();
        }
    }

    public void ClearCache()
    {
        int count = _images.Count;
        for (int index = 0; index < count; index++)
        {
            IImageCacheLibrary? library = _images[index];
            if (library is { Initialized: true })
                library.ClearCache();
        }
    }

    public object? GetCachedImage(int imageIndex, ref int offsetX, ref int offsetY)
    {
        IImageCacheLibrary? library = _indexResolver.IndexOf(0);
        return library is null ? null : library.GetCachedImage(imageIndex, ref offsetX, ref offsetY);
    }
}
