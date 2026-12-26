# Developing on Windows

Date: 2026-12-26

Operational guidance for a Windows workstation. Everything here is about the developer's machine;
the test suite's own isolation rules live in [testing style](testing-style.md) and the gates in
[quality gates](quality-gates.md). A fresh worktree is prepared as quality gates describes before its
first gate.

The `net472` tests run only on Windows. A Windows workstation is the only place that shows their result
before CI.

## Native AOT publishing

The Native AOT executables and the package consumer are published with ILCompiler, which links with the
platform linker: a workstation needs the Visual Studio Build Tools workload "Desktop development with C++"
(MSVC and a Windows SDK). Without it the publish fails with "Platform linker not found".

With the Visual Studio 2026 Build Tools, ILCompiler finds the linker through `VsDevCmd.bat`, which
calls `vswhere.exe` by its bare name from the Visual Studio Installer folder. A native AOT publish run by
hand, from a shell that sets `NoDefaultCurrentDirectoryInExePath` and has no Installer folder on `PATH`,
fails with "'vswhere.exe' is not recognized" inside the linker command and then MSB3073: put
`C:\Program Files (x86)\Microsoft Visual Studio\Installer` on that process's `PATH` rather than
clearing the variable.
