using GameOfGeeM2.CSharp.Common;

CheckListSemantics();
CheckHashAndIndexSemantics();
CheckLockSemantics();
CheckPascalSourceContract();
Console.WriteLine("Wave14 Common/HashList strict Release checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckListSemantics()
{
    var list = new THashList(1); // Every key shares a bucket; chain and list orders are independent.
    list.Add("dup", new IntPtr(1));
    THashItem oldest = list.First!;
    list.Add("other", new IntPtr(2));
    list.Add("dup", new IntPtr(3));
    THashItem newest = list.Last!;
    Check(list.Count == 3 && list.Find("dup") == new IntPtr(3), "Add permits duplicates and lookup selects the newest bucket entry");
    Check(list.First == oldest && list.Last == newest && oldest.Next!.Next == newest, "Add appends in iteration order");
    Check(list.Exists("dup") && list.ExistsPos("dup") == 0, "Exists and ExistsPos report the matching bucket");

    list.Remove(oldest); // The Delphi overload delegates by key, rather than removing node identity.
    Check(list.Count == 2 && list.Find("dup") == new IntPtr(1), "node overload removes the newest duplicate by key");
    Check(list.Last == list.First!.Next && list.Last!.Prev == list.First, "removing the tail repairs ordered links");

    list.Insert("dup", new IntPtr(4));
    Check(list.First!.Item == new IntPtr(4) && list.Find("dup") == new IntPtr(4), "Insert prepends list and bucket chains");
    Check(list.First.Next!.Prev == list.First && list.Last!.Next is null, "Insert maintains bidirectional order links");
    Check(list.Modify("dup", new IntPtr(5)) && list.Find("dup") == new IntPtr(5), "Modify updates only the newest duplicate");
    Check(!list.Modify("missing", IntPtr.Zero), "Modify reports a missing key");

    list.Remove("dup");
    Check(list.Find("dup") == new IntPtr(1) && list.Count == 2, "key removal deletes the newest matching duplicate");
    list.Remove("absent");
    Check(list.Count == 2, "removing an absent key leaves count unchanged");
    Check(list.Prev(list.First) is null && list.Next(list.Last) is null, "Prev and Next return null at the ends");
    Check(list.Prev(null) is null && list.Next(null) is null, "Prev and Next accept null nodes");

    list.Clear();
    Check(list.Count == 0 && list.First is null && list.Last is null && !list.Exists("other"), "Clear unlinks every node and empties the bucket chain");
    list.Clear();
    Check(list.Count == 0, "Clear is idempotent on an empty list");

    var caseSensitive = new THashList(256);
    caseSensitive.Add("Name", new IntPtr(6));
    caseSensitive.Add("name", new IntPtr(7));
    Check(caseSensitive.Find("Name") == new IntPtr(6) && caseSensitive.Find("name") == new IntPtr(7), "key comparison remains case-sensitive");
}

static void CheckHashAndIndexSemantics()
{
    var crc8 = new THashList(256);
    Check(crc8.GetHash("123456789") == 0xF4, "CRC8 matches the Delphi table");
    Check(crc8.GetHash(string.Empty) == 0, "CRC8 of an empty key is zero");

    var crc16 = new THashList(257);
    Check(crc16.GetHash("A") == 0x9479u, "CRC16 processes the source's UTF-16 byte count and zero extension");
    Check(crc16.ExistsPos("missing") == -1, "ExistsPos returns -1 for a missing key");

    var crc32 = new THashList(65537);
    Check(crc32.GetHash("A") == 0x10000u, "CRC32 applies the source size-minus-one mask");

    var index = new THashList(257);
    index.Add("-42", new IntPtr(999));
    uint expectedBucket = index.GetHash("-42") % 257;
    Check(index.IndexOf(new IntPtr(-42)) == (int)expectedBucket, "IndexOf hashes the signed 32-bit pointer text and returns its bucket index");
    Check(index.IndexOf(new IntPtr(1234567)) == -1, "IndexOf returns -1 when the pointer-derived key is absent");
}

static void CheckLockSemantics()
{
    var list = new THashList(8);
    list.Lock();
    Check(list.TryLock(), "TryLock succeeds recursively on an owned Delphi-style critical section");
    list.UnLock();
    list.UnLock();

    list.Lock();
    bool acquiredByOtherThread = true;
    var contender = new Thread(() => acquiredByOtherThread = list.TryLock());
    contender.Start();
    contender.Join();
    list.UnLock();
    Check(!acquiredByOtherThread, "TryLock fails while another thread owns the critical section");
}

static void CheckPascalSourceContract()
{
    string root = FindGameRoot();
    string source = File.ReadAllText(Path.Combine(root, "Common", "HashList.pas"))
        .Replace("\r\n", "\n", StringComparison.Ordinal);

    Check(source.Contains("Bucket^.Next := Buckets[Hash]", StringComparison.Ordinal) &&
          source.Contains("Buckets[Hash] := Bucket", StringComparison.Ordinal),
        "Delphi Add and Insert prepend bucket-chain entries");
    Check(source.Contains("procedure THashList.Remove(HashItem: PHashItem);\nbegin\n  Remove(HashItem.Link.Key);", StringComparison.Ordinal),
        "Delphi node removal delegates to key removal");
    Check(source.Contains("Key := IntToStr(Integer(Item))", StringComparison.Ordinal) &&
          source.Contains("Result := Hash", StringComparison.Ordinal),
        "Delphi IndexOf converts a pointer to signed 32-bit text and returns the bucket index");
    Check(source.Contains("procedure THashList.Lock;\nbegin\n  EnterCriticalSection(FCriticalSection);", StringComparison.Ordinal) &&
          source.Contains("function THashList.TryLock: Boolean;\nbegin\n  Result := TryEnterCriticalSection(FCriticalSection);", StringComparison.Ordinal),
        "Delphi locking is explicit and uses a recursive critical section");
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "HashList.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}
