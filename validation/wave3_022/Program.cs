using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.State;

if (Marshal.SizeOf<DiceInfo>() != 28 || Marshal.OffsetOf<DiceInfo>(nameof(DiceInfo.PlayTick)).ToInt32() != 24) throw new Exception("TDiceInfo packed layout");
if (FStateLayout.AdjustAbilityHints.Length != 9 || FStateLayout.NormalizeHintWindow(-1) != 0 || FStateLayout.NormalizeHintWindow(3) != 0 || FStateLayout.NormalizeHintWindow(2) != 2) throw new Exception("FState constants");
if ((int)SpotDialogMode.PleaseDrink != 4) throw new Exception("spot dialog enum ordinal");

var groups = new GuildGroupList();
GuildGroup g1 = groups.Add(1, "战士");
g1.Members.Add("甲");
groups.Add(2, "法师");
if (groups.FindGroupIndex("戰士") != -1) throw new Exception("unexpected traditional character equivalence");
if (groups.FindGroupIndex("战士") != 0 || !groups.DeleteGroupByName("战士") || groups.DeleteGroupByIndex(-1) || groups[10] is not null) throw new Exception("group list behavior");
groups.Clear();
if (groups.Count != 0) throw new Exception("group clear");

var guilds = new ShowGuildList();
guilds.Add("低", 2, 100);
guilds.Add("高总", 5, 20);
guilds.Add("高少", 5, 10);
guilds.Add("高总2", 5, 20);
guilds.DoSort();
var sorted = guilds.Snapshot();
if (sorted[0].OnlineCount != 5 || sorted[0].Count != 20 || sorted[1].OnlineCount != 5 || sorted[1].Count != 20 || sorted[2].Count != 10 || sorted[3].OnlineCount != 2) throw new Exception("guild sort ordering");
if (!sorted.Select(item => item.GuildName).SequenceEqual(new[] { "高总2", "高总", "高少", "低" })) throw new Exception("Delphi midpoint quicksort exchange order: " + string.Join(",", sorted.Select(item => item.GuildName)));
if (GuildPageSlice.StatusText(new ShowGuildInfo("空", 0, 0)) != "-/-" || GuildPageSlice.StatusText(new ShowGuildInfo("甲", 2, 5)) != "2/5") throw new Exception("guild status formatting");
var pageItems = GuildListAggregation.GetPageItems(guilds, 99, 2, out GuildPageSlice page);
if (page.Page != 1 || page.MaxPage != 1 || page.StartIndex != 2 || page.EndIndex != 3 || pageItems.Count != 2) throw new Exception("guild page clamp");
GuildListAggregation.GetPageItems(guilds, -3, 0, out page);
if (page.Page != 0 || page.PageCount != 9 || page.MaxPage != 0 || page.Count != 4) throw new Exception("fallback page size");
var emptySlice = GuildListAggregation.GetPage(new ShowGuildList(), 7, 0);
if (!emptySlice.IsEmpty || emptySlice.Page != 7 || emptySlice.PageCount != 0) throw new Exception("empty guild page keeps requested page");

Encoding gbk = FStateLayout.GetAnsiEncoding(936);
var user = new GuildJoinUser("传奇玩家甲乙丙丁戊己庚", 1, 2, true, 0x12345678, 45291.25);
byte[] record = GuildJoinUserCodec.Encode(user, gbk);
if (record.Length != 36 || record[0] != 20 || record[21] != 1 || record[22] != 2 || record[23] != 1) throw new Exception("guild user record header");
if (BitConverter.ToUInt32(record, 24) != 0x12345678 || BitConverter.ToDouble(record, 28) != 45291.25) throw new Exception("guild user little endian fields");
GuildJoinUser decoded = GuildJoinUserCodec.Decode(record, gbk);
if (decoded.Sex != 1 || decoded.Job != 2 || !decoded.Online || decoded.Level != 0x12345678 || decoded.DelphiLastLogin != 45291.25 || decoded.UserName != gbk.GetString(gbk.GetBytes(user.UserName).AsSpan(0, 20))) throw new Exception("guild user decode/truncation");
var users = new GuildJoinUserList();
users.Add(decoded);
if (users.Count != 1 || users[8] is not null || GuildJoinUserCodec.DecodeMany(GuildJoinUserCodec.EncodeMany(users.Snapshot(), gbk), gbk).Count != 1) throw new Exception("guild join list and bulk codec");
try { GuildJoinUserCodec.DecodeMany(new byte[37], gbk); throw new Exception("partial record accepted"); } catch (ArgumentException) { }
Console.WriteLine("FState model/layout/aggregation checks passed.");
