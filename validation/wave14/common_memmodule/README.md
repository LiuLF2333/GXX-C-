# Wave 14 Common MemoryModule check

This focused validator covers behavior that the existing DLLLoader relocation checks do not: `MemoryLoadLibary`'s attach flag, `MemoryFreeLibrary`'s detach suppression, TLS callback ordering, and failed-load cleanup. It compiles the facade and backend with nullable analysis and warnings treated as errors.

The runtime fixture is a minimal PE32 image with no entry point, imports, TLS directory, or native code. On x86 Windows it exercises successful mapping with attach suppressed and disposal with detach suppressed. On other platforms it confirms the existing x86-only backend boundary. TLS behavior is checked against both the Delphi ordering and the managed loader's corresponding call sequence; no arbitrary native callback is executed by the test.

The C# backend remains PE32/I386-only. Delphi's x64 DIR64 and TLS paths are outside this backend's supported architecture.
