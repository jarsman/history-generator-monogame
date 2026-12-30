using System.Globalization;
using HistoryGen.Core.Legends;

namespace Client.Screens;

/// <summary>The story that a writer collects from a world is kept, one for each world.</summary>
public sealed partial class WorldScreen
{
    /// <summary>A note is not written to the disk with each letter.</summary>
    private const float SecondsToKeep = 1f;

    /// <summary>Null as long as there is no world, or if there is a draft that cannot be read. Then it is not overwritten.</summary>
    private string? _draftName;
    private bool _isDraftNew;
    private float _draftTime;

    private void ReadDraft(WorldView world)
    {
        _draftName = string.Create(CultureInfo.InvariantCulture, $"story-{Settings.Seed}-{_made.Size}-{_made.Climate}-{_yearsMade}");
        _isDraftNew = false;
        StoryDraft? draft = null;
        if (!_game.Saves.TryRead(_draftName, out string? text) || (text is not null && (draft = StoryDraft.Parse(text, world.Facts)) is null))
        {
            _draftName = null;
        }
        draft ??= new StoryDraft();
        draft.Changed += () => (_isDraftNew, _draftTime) = (true, 0f);
        _legends.Read(_book!, draft);
    }

    /// <summary>Writes the draft, some time after its last change.</summary>
    private void KeepDraft(float seconds)
    {
        if (_isDraftNew && (_draftTime += seconds) >= SecondsToKeep)
        {
            _isDraftNew = false;
            if (_draftName is not null)
            {
                _game.Saves.Write(_draftName, _legends.Draft.ToText());
            }
        }
    }
}
