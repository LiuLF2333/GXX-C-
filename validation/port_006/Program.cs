using GameOfGeeM2.CSharp.TcpListServer;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var sync = new TWinSRWLock();

// Exclusive ownership by another thread blocks both kinds of non-blocking acquisition.
using var exclusiveEntered = new ManualResetEventSlim();
using var releaseExclusive = new ManualResetEventSlim();
var exclusiveOwner = new Thread(() =>
{
    sync.AcquireExclusive();
    exclusiveEntered.Set();
    releaseExclusive.Wait();
    sync.ReleaseExclusive();
});
exclusiveOwner.Start();
Require(exclusiveEntered.Wait(TimeSpan.FromSeconds(5)), "exclusive owner did not acquire");
Require(!sync.TryBeginWrite(), "exclusive Try should fail while another thread holds exclusive");
Require(!sync.TryBeginRead(), "shared Try should fail while another thread holds exclusive");
releaseExclusive.Set();
Require(exclusiveOwner.Join(TimeSpan.FromSeconds(5)), "exclusive owner did not finish");

using var readerEntered = new ManualResetEventSlim();
using var releaseReader = new ManualResetEventSlim();
using var writerEntered = new ManualResetEventSlim();
var reader = new Thread(() =>
{
    sync.AcquireShared();
    readerEntered.Set();
    releaseReader.Wait();
    sync.ReleaseShared();
});
reader.Start();
Require(readerEntered.Wait(TimeSpan.FromSeconds(5)), "reader did not acquire");

// A second reader can coexist, while a writer cannot pass the active reader.
Require(sync.TryBeginRead(), "shared Try should coexist with a reader");
sync.EndRead();
Require(!sync.TryBeginWrite(), "exclusive Try should fail while a reader is active");

var writer = new Thread(() =>
{
    sync.BeginWrite();
    writerEntered.Set();
    sync.EndWrite();
});
writer.Start();
Require(!writerEntered.Wait(TimeSpan.FromMilliseconds(100)), "writer passed an active reader");
releaseReader.Set();
Require(writerEntered.Wait(TimeSpan.FromSeconds(5)), "writer did not acquire after reader release");

Require(reader.Join(TimeSpan.FromSeconds(5)), "reader did not finish");
Require(writer.Join(TimeSpan.FromSeconds(5)), "writer did not finish");
Console.WriteLine("WinSRWLock checks passed.");
