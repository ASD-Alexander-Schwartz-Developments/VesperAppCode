# Contributing to VesperApp

VesperApp is developed by ASD. The source is public so that you can read it, build it and check what it does.

**Bug reports are welcome. Pull requests are by arrangement.**

## Report a bug or ask for a feature

Open an [issue](https://github.com/ASD-Alexander-Schwartz-Developments/VesperAppCode/issues/new/choose) and fill in the form. One problem per issue.

A good bug report has:

- the VesperApp version (window title, or the Software Upgrades tab) and your operating system;
- the device type and its firmware version, if a device is involved;
- the steps, what happened and what you expected;
- the log files (the form says where they are).

Look through a log before you attach it: it contains folder names from your computer and device serial numbers.

Not for the issue list:

- **A security problem.** Write to the address in [SECURITY.md](SECURITY.md). Do not open a public issue.
- **Products, orders and repairs.** Use [asd-tech.com/contact-us](https://asd-tech.com/contact-us/).

## Documentation

The user documentation is the [wiki](https://github.com/ASD-Alexander-Schwartz-Developments/VesperAppCode/wiki), also shown in the app under **Help**. Its source is `VesperApp/docs/wiki` in this repository; the wiki is published from there with each release, and an edit made in the wiki itself is overwritten. If a page is wrong or unclear, open an issue.

## Pull requests

We do not take unsolicited pull requests. If you want to change the code, open an issue first and say what you want to do. When we agree on the change, we tell you how to send it.

Why: VesperApp is released together with device firmware and with closed-source plugin packs. A change has to be tested on the hardware and has to fit that release.

A pull request that was not agreed in an issue is closed with a pointer to this page.

For an agreed change:

- work from `master`; it is the only branch;
- keep the change to what was agreed;
- add or update the tests, and run them (below);
- update the wiki page in `VesperApp/docs/wiki` if what the user sees changes;
- your contribution is licensed under the licence of this repository (LGPL-3.0, see `LICENSE`). We may ask you to confirm this in writing before we merge.

## Build and test

You need the .NET 8 SDK. From the repository root:

```
dotnet build VesperApp.sln -c Release
dotnet test VesperApp.Tests/VesperApp.Tests.csproj -c Release
dotnet run --project VesperApp/VesperApp.csproj
```

The tests need no device and no display. A local build has no update, firmware or plugin feed configured, so those pages report "unavailable"; see [README.md](README.md).

## Conduct

The [Code of Conduct](CODE_OF_CONDUCT.md) applies to the issues, pull requests and every other place of this project.
