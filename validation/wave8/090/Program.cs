using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var source = new DxSexPanel { IsMale = false, UseSetting2 = true };
source.SexImageSetting.Male = 7;
source.SexImageSetting.Female = 8;
source.SexImageSetting2.Male = 17;
source.SexImageSetting2.Female = 18;

var destination = new DxSexPanel { IsMale = true, UseSetting2 = false };
destination.SexImageSetting.Male = 1;
destination.SexImageSetting.Female = 2;
destination.SexImageSetting2.Male = 11;
destination.SexImageSetting2.Female = 12;

Wave8_090_DxSexPanelAssignSettings.CopySettings(destination, source);

Check(destination.IsMale, "Delphi Assign leaves the destination sex selection unchanged");
Check(!destination.UseSetting2, "Delphi Assign leaves the selected setting unchanged");
Check(destination.SexImageSetting.Male == 7 && destination.SexImageSetting.Female == 8,
    "primary image indexes are copied");
Check(destination.SexImageSetting2.Male == 17 && destination.SexImageSetting2.Female == 18,
    "secondary image indexes are copied");

Console.WriteLine("Wave8/090 DxSexPanel assignment checks passed.");
