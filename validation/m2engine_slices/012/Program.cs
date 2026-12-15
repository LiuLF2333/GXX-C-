using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void That(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
}

// Keys other than Ctrl+F are ignored and leave adapters untouched.
{
    ushort key = (ushort)'G';
    bool handled = MonsterConfigSelectedPolicy.HandleFindHumanoid(ref key, controlDown: true, prompt: null, monsters: null);
    That(!handled && key == (ushort)'G', "other key ignored");
    key = MonsterConfigSelectedPolicy.FindKey;
    handled = MonsterConfigSelectedPolicy.HandleFindHumanoid(ref key, controlDown: false, prompt: null, monsters: null);
    That(!handled && key == MonsterConfigSelectedPolicy.FindKey, "F without Ctrl ignored");
}

// Ctrl+F clears the key before showing the exact prompt. Cancellation and empty input do not inspect the list.
{
    ushort key = MonsterConfigSelectedPolicy.FindKey;
    var prompt = new TestPrompt(accept: false, value: "ignored", onPrompt: () => That(key == 0, "key consumed before dialog"));
    var monsters = new TestMonsterList(["A", "B"], selectedIndex: 1);
    bool handled = MonsterConfigSelectedPolicy.HandleFindHumanoid(ref key, true, prompt, monsters);
    That(handled && key == 0, "Ctrl+F cancellation consumes key");
    That(prompt.Title == MonsterConfigSelectedPolicy.FindTitle && prompt.Prompt == MonsterConfigSelectedPolicy.FindPrompt, "prompt text");
    That(monsters.ReadIndices.Count == 0 && monsters.SelectedIndexValue == 1, "cancel does not read or change list selection");
}

{
    ushort key = MonsterConfigSelectedPolicy.FindKey;
    var prompt = new TestPrompt(accept: true, value: string.Empty);
    var monsters = new TestMonsterList(["A", "B"], selectedIndex: 0);
    MonsterConfigSelectedPolicy.HandleFindHumanoid(ref key, true, prompt, monsters);
    That(monsters.ReadIndices.Count == 0 && monsters.SelectedIndexValue == 0, "empty query stops before list access");
}

// Search is ordinal, case-sensitive, untrimmed, ascending, and selects the first exact duplicate.
{
    ushort key = MonsterConfigSelectedPolicy.FindKey;
    var prompt = new TestPrompt(accept: true, value: "Human");
    var monsters = new TestMonsterList(["human", "Human", "Human", "Other"], selectedIndex: 3);
    MonsterConfigSelectedPolicy.HandleFindHumanoid(ref key, true, prompt, monsters);
    That(monsters.ReadIndices.SequenceEqual(new[] { 0, 1 }), "ascending exact search ends at first match");
    That(monsters.SelectedIndexValue == 1, "first exact duplicate selected");
}

// No match and whitespace input are left as-is; no trimming or selection reset occurs.
{
    ushort key = MonsterConfigSelectedPolicy.FindKey;
    var prompt = new TestPrompt(accept: true, value: "Human ");
    var monsters = new TestMonsterList(["Human", "Human"], selectedIndex: 0);
    MonsterConfigSelectedPolicy.HandleFindHumanoid(ref key, true, prompt, monsters);
    That(monsters.ReadIndices.SequenceEqual(new[] { 0, 1 }), "no-match search inspects all items");
    That(monsters.SelectedIndexValue == 0, "no match leaves prior selection unchanged");
}

Console.WriteLine("MonsterConfig Ctrl+F selection checks passed.");

sealed class TestPrompt(bool accept, string value, Action? onPrompt = null) : IMonsterConfigNamePrompt
{
    public string? Title { get; private set; }
    public string? Prompt { get; private set; }
    public bool TryInput(string title, string prompt, out string result)
    {
        Title = title;
        Prompt = prompt;
        onPrompt?.Invoke();
        result = value;
        return accept;
    }
}

sealed class TestMonsterList(IReadOnlyList<string> items, int selectedIndex) : IMonsterConfigNameList
{
    public List<int> ReadIndices { get; } = [];
    public int SelectedIndexValue { get; private set; } = selectedIndex;
    public int Count => items.Count;
    public string GetItem(int index)
    {
        ReadIndices.Add(index);
        return items[index];
    }
    public int SelectedIndex
    {
        set => SelectedIndexValue = value;
    }
}
