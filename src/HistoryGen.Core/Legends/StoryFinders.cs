namespace HistoryGen.Core.Legends;

/// <summary>
/// What searches a history for its stories. That takes a while, and what it finds does not depend on how a book
/// writes names, so the books of one history share it.
/// </summary>
internal sealed class StoryFinders(Facts facts)
{
    private Ties? _ties;
    private TaleFinder? _tales;
    private SagaFinder? _sagas;
    private OathFinder? _oaths;
    private IReadOnlyList<Novel>? _novels;

    public Ties Ties => _ties ??= new Ties(facts);

    public TaleFinder Tales => _tales ??= new TaleFinder(facts, Ties);

    public SagaFinder Sagas => _sagas ??= new SagaFinder(facts, Ties, Tales);

    public OathFinder Oaths => _oaths ??= new OathFinder(facts);

    public IReadOnlyList<Novel> Novels => _novels ??= new NovelFinder(facts, Ties, Tales).Find();
}
