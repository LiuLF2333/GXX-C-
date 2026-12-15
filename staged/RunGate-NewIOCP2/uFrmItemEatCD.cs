using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Cooldowns in milliseconds for the seven item categories of one job.</summary>
public struct ItemEatCooldownTimes
{
    public uint NormalHP;
    public uint NormalMP;
    public uint NormalHPMP;
    public uint SpecialHP;
    public uint SpecialMP;
    public uint SpecialHPMP;
    public uint Other;
}

/// <summary>Three jobs for humans and three for heroes, matching TEatItemCDConfig.</summary>
public sealed class ItemEatCooldownConfiguration
{
    public ItemEatCooldownTimes[] Human { get; } = new ItemEatCooldownTimes[3];
    public ItemEatCooldownTimes[] Hero { get; } = new ItemEatCooldownTimes[3];

    public ItemEatCooldownConfiguration Clone()
    {
        var copy = new ItemEatCooldownConfiguration();
        Array.Copy(Human, copy.Human, Human.Length);
        Array.Copy(Hero, copy.Hero, Hero.Length);
        return copy;
    }
}

/// <summary>
/// Adapter for GateShare's g_EatItemCDConfig and the host TIniFile. CommitConfiguration
/// must update the shared global before WriteInteger is called, as in the Delphi handler.
/// </summary>
public interface IItemEatCooldownHost
{
    ItemEatCooldownConfiguration ReadConfiguration();
    void CommitConfiguration(ItemEatCooldownConfiguration configuration);
    void WriteInteger(string section, string key, int value);
}

/// <summary>Pure field/key mapping retained from uFrmItemEatCD.pas.</summary>
public static class ItemEatCooldownRules
{
    public static readonly string[] FieldNames =
    ["NormalHP", "NormalMP", "NormalHPMP", "SpecialHP", "SpecialMP", "SpecialHPMP", "Other"];

    public static uint GetValue(ItemEatCooldownTimes row, int fieldIndex) => fieldIndex switch
    {
        0 => row.NormalHP,
        1 => row.NormalMP,
        2 => row.NormalHPMP,
        3 => row.SpecialHP,
        4 => row.SpecialMP,
        5 => row.SpecialHPMP,
        6 => row.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(fieldIndex))
    };

    public static void SetValue(ref ItemEatCooldownTimes row, int fieldIndex, uint value)
    {
        switch (fieldIndex)
        {
            case 0: row.NormalHP = value; break;
            case 1: row.NormalMP = value; break;
            case 2: row.NormalHPMP = value; break;
            case 3: row.SpecialHP = value; break;
            case 4: row.SpecialMP = value; break;
            case 5: row.SpecialHPMP = value; break;
            case 6: row.Other = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(fieldIndex));
        }
    }

    /// <summary>Delphi TIniFile.WriteInteger accepts a signed Integer; preserve its bit pattern.</summary>
    public static int AsDelphiIniInteger(uint value) => unchecked((int)value);
}

/// <summary>
/// WinForms port of uFrmItemEatCD.pas. It edits the seven cooldown values for each of
/// three jobs, for both human and hero items, and only commits them when OK is clicked.
/// </summary>
public sealed class TFrmItemEatCD : Form
{
    private static readonly string[] FieldCaptions =
    ["普通HP药物：", "普通MP药物：", "普通HPMP药：", "特殊HP药物：", "特殊MP药物：", "特殊HPMP药：", "其它类药物："];
    private static readonly string[] JobCaptions = ["战士", "法师", "道士"];
    private readonly IItemEatCooldownHost _host;
    private readonly NumericUpDown[,] _humanInputs = new NumericUpDown[3, 7];
    private readonly NumericUpDown[,] _heroInputs = new NumericUpDown[3, 7];

    public TFrmItemEatCD(IItemEatCooldownHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "吃药CD设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(530, 466);
        Font = new Font("SimSun", 9f, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleMode = AutoScaleMode.None;

        BuildSection("人物吃药CD设置 [毫秒]", _humanInputs, 8);
        BuildSection("英雄吃药CD设置 [毫秒]", _heroInputs, 220);

        var ok = new Button
        {
            Name = "btnOK",
            Text = "确定",
            Location = new Point(447, 432),
            Size = new Size(75, 25),
            UseVisualStyleBackColor = true
        };
        ok.Click += (_, _) => AcceptChanges();
        Controls.Add(ok);

        LoadConfiguration(_host.ReadConfiguration());
    }

    public NumericUpDown GetInput(bool hero, int jobIndex, int fieldIndex)
    {
        if ((uint)jobIndex >= 3) throw new ArgumentOutOfRangeException(nameof(jobIndex));
        if ((uint)fieldIndex >= 7) throw new ArgumentOutOfRangeException(nameof(fieldIndex));
        return (hero ? _heroInputs : _humanInputs)[jobIndex, fieldIndex];
    }

    public static bool ShowFrmItemEatCD(IWin32Window? owner, IItemEatCooldownHost host)
    {
        using var form = new TFrmItemEatCD(host);
        return (owner is null ? form.ShowDialog() : form.ShowDialog(owner)) == DialogResult.OK;
    }

    private void BuildSection(string caption, NumericUpDown[,] inputs, int top)
    {
        var section = new GroupBox
        {
            Text = caption,
            Location = new Point(7, top),
            Size = new Size(515, 206)
        };
        Controls.Add(section);

        for (int job = 0; job < 3; job++)
        {
            var group = new GroupBox
            {
                Text = JobCaptions[job],
                Location = new Point(8 + job * 168, 15),
                Size = new Size(162, 184)
            };
            section.Controls.Add(group);

            for (int field = 0; field < 7; field++)
            {
                int y = 13 + field * 24;
                group.Controls.Add(new Label
                {
                    Text = FieldCaptions[field],
                    Location = new Point(7, y + 3),
                    Size = new Size(73, 16),
                    AutoEllipsis = true
                });

                string role = ReferenceEquals(inputs, _heroInputs) ? "Hero" : "Hum";
                string name = $"se{role}{ItemEatCooldownRules.FieldNames[field]}{job}";
                var numeric = new NumericUpDown
                {
                    Name = name,
                    Location = new Point(79, y),
                    Size = new Size(76, 21),
                    // Delphi's TSpinEditEx.Value is a signed Integer. The
                    // DFM's MinValue=MaxValue=0 means the control is unbounded,
                    // so LongWord fields with the high bit set appear negative.
                    Minimum = int.MinValue,
                    Maximum = int.MaxValue,
                    ThousandsSeparator = false,
                    DecimalPlaces = 0,
                    Increment = 1,
                    TextAlign = HorizontalAlignment.Right
                };
                inputs[job, field] = numeric;
                group.Controls.Add(numeric);
            }
        }
    }

    private void LoadConfiguration(ItemEatCooldownConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (configuration.Human.Length != 3 || configuration.Hero.Length != 3)
            throw new ArgumentException("Item cooldown configuration must contain three jobs for each role.", nameof(configuration));

        for (int job = 0; job < 3; job++)
        {
            for (int field = 0; field < 7; field++)
            {
                _humanInputs[job, field].Value = Wave9_062_ItemEatCooldownSpinValuePolicy.ToSpinValue(
                    ItemEatCooldownRules.GetValue(configuration.Human[job], field));
                _heroInputs[job, field].Value = Wave9_062_ItemEatCooldownSpinValuePolicy.ToSpinValue(
                    ItemEatCooldownRules.GetValue(configuration.Hero[job], field));
            }
        }
    }

    public void AcceptChanges()
    {
        var configuration = new ItemEatCooldownConfiguration();
        for (int job = 0; job < 3; job++)
        {
            ItemEatCooldownTimes human = default;
            ItemEatCooldownTimes hero = default;
            for (int field = 0; field < 7; field++)
            {
                ItemEatCooldownRules.SetValue(ref human, field, Wave9_062_ItemEatCooldownSpinValuePolicy.FromSpinValue(
                    decimal.ToInt32(_humanInputs[job, field].Value)));
                ItemEatCooldownRules.SetValue(ref hero, field, Wave9_062_ItemEatCooldownSpinValuePolicy.FromSpinValue(
                    decimal.ToInt32(_heroInputs[job, field].Value)));
            }
            configuration.Human[job] = human;
            configuration.Hero[job] = hero;
        }

        _host.CommitConfiguration(configuration);
        WriteRole("HumanItemEatCD", configuration.Human);
        WriteRole("HeroItemEatCD", configuration.Hero);
        DialogResult = DialogResult.OK;
    }

    private void WriteRole(string section, ItemEatCooldownTimes[] role)
    {
        for (int job = 0; job < role.Length; job++)
        {
            string prefix = (job + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int field = 0; field < ItemEatCooldownRules.FieldNames.Length; field++)
            {
                string key = prefix + ItemEatCooldownRules.FieldNames[field];
                uint value = ItemEatCooldownRules.GetValue(role[job], field);
                _host.WriteInteger(section, key, ItemEatCooldownRules.AsDelphiIniInteger(value));
            }
        }
    }
}
