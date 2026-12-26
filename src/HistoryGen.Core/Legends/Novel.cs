namespace HistoryGen.Core.Legends;

/// <summary>
/// The outline of a novel that lies in the history: several tales of one world that run into each other,
/// woven into one plot and told from more than one point of view. Like a tale, it holds only events that did happen.
/// </summary>
/// <param name="Strands">The tales it is woven from. The hero of each is a voice of the novel, the main one first.</param>
/// <param name="Climax">The scene that the most of it runs towards.</param>
/// <param name="Theme">What the climax is about.</param>
public sealed record Novel(IReadOnlyList<Tale> Strands, IReadOnlyList<NovelPart> Parts, Fact Climax, NovelTheme Theme)
{
    /// <summary>The people through whose eyes it is told, the main one first.</summary>
    public IEnumerable<int> Voices => Strands.Select(s => s.Hero);

    /// <summary>All chapters, in the order of reading.</summary>
    public IEnumerable<NovelChapter> Chapters => Parts.SelectMany(p => p.Chapters);
}

public sealed record NovelPart(NovelPartKind Kind, IReadOnlyList<NovelChapter> Chapters);

/// <param name="Voice">Through whose eyes it is told. Null if none of the voices lived then.</param>
/// <param name="Scenes">What happens in it, in the order of reading.</param>
/// <param name="Hidden">A murder that the reader has seen and that matters to the voice, who does not know who did it.</param>
/// <param name="Return">A later chapter in which something from this one has its consequence, as its place among all chapters.</param>
/// <param name="Bond">A bond that begins in it and ends badly.</param>
public sealed record NovelChapter(int? Voice, IReadOnlyList<Fact> Scenes, Fact? Hidden, int? Return, NovelBond? Bond = null);

/// <summary>Two people who marry or become friends in one chapter, and what one does to the other in a later one.</summary>
/// <param name="Chapter">The later chapter, as its place among all chapters.</param>
public sealed record NovelBond(int A, int B, int Chapter, Fact End);

/// <summary>The parts of a novel, in the order of reading. It may be without the first and the last.</summary>
public enum NovelPartKind
{
    /// <summary>Old oaths and curses, from before anyone in it was born.</summary>
    Prologue,
    Beginning,
    Knot,
    Reckoning,
    After,
}
