# CI and releases

For maintainers: what the CI does and how to publish a new version of `Xanadu.Audio.Miniaudio.Bindings`.

## CI

`.github/workflows/ci.yml` runs on every push to `main`, on every pull request, and on tags `v*`. Its steps call
`build.cs`, so they do the same as a local build.

| Job | Content |
| --- | --- |
| `generated` | Runs `generate` and fails if the checked-in catalog or bindings differ from the result |
| `native` | Builds the native library for all RIDs: linux-x64, linux-arm64, Windows, macOS and iOS, Android |
| `test` | Runs the tests on linux-x64, linux-arm64, win-x64, win-arm64, osx-x64 and osx-arm64, for .NET 10 and .NET 11 |
| `pack` | Checks that every native library is present and, for a tag, that the tag matches the version; packs the nupkg and snupkg (artifact `nupkg`) |
| `package-test` | Runs a small application against the packed package on Windows, Linux and macOS |
| `publish` | Tags `v*` only: pushes the package to nuget.org and creates a GitHub release |

Every commit on `main` therefore produces a tested package in the artifact `nupkg`; a tag only adds `publish`.

Dependabot (`.github/dependabot.yml`) proposes updates of the GitHub actions, the NuGet packages, ClangSharp and the
SDK once a week. Update the submodule `externals/miniaudio` by hand (see [Updating miniaudio](#updating-miniaudio)).

## Versions

The package version is the miniaudio version plus a revision: `0.11.25.1` contains miniaudio 0.11.25.

- `MiniaudioVersion` comes from `miniaudio.h`; the generator writes it to the bindings project's
  `Directory.Build.props`. Do not edit it by hand.
- `PackageRevision` in `Xanadu.Audio.Miniaudio.Bindings.csproj` counts the releases for one miniaudio version.

nuget.org never deletes a version; you can only unlist it. Fix a broken release with a new revision.

## One-time setup

`publish` uses [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing): the workflow
exchanges a GitHub OIDC token for a short-lived API key, so the repository stores no API key.

1. **nuget.org**: in your account's Trusted Publishing settings, add a policy for GitHub Actions with the repository
   owner, the repository name, the workflow file `ci.yml` and the environment `nuget`.
2. **GitHub**, in the repository settings:
   - Environments: add the environment `nuget`. Add yourself as required reviewer, so every release waits for your
     approval, and limit its deployments to tags `v*`.
   - Secrets and variables, Actions: add the secret `NUGET_USER` with your nuget.org user name (not the email
     address).

## Creating a release

1. **Set the version.** Raise `PackageRevision` in `Xanadu.Audio.Miniaudio.Bindings.csproj` by one. After a
   miniaudio update it is already 1. Replace `PackageReleaseNotes` there with the changes of this version.
2. **Check locally.** The generated code must be current and the tests must pass:

   ```powershell
   dotnet run build.cs -- generate
   git status                            # no changes
   dotnet run build.cs -- test
   ```

3. **Push** the version change to `main` and wait until the CI run of that commit is green:

   ```powershell
   git push
   gh run watch
   ```

4. **Check the package.** Download the artifact `nupkg` of that run (`gh run download <run id> --name nupkg`) and
   open the nupkg as a zip. It must contain `lib/net10.0`, `lib/net11.0`, the native libraries of all RIDs under
   `runtimes/`, `native/ios/xanadu-miniaudio.xcframework`, `README.md` and `THIRD-PARTY-NOTICES.md`.
5. **Tag** the same commit with `v` plus the package version and push the tag:

   ```powershell
   git tag v0.11.25.1
   git push origin v0.11.25.1
   ```

6. **Approve** the deployment to the environment `nuget` when the tag's run reaches `publish`.
7. **Check the result**: the GitHub release with the packages and generated notes, and the package page on nuget.org.
   nuget.org validates and indexes a new version for a few minutes before it can be installed.

If the tag's run fails before `publish`, nothing is published. Fix the cause on `main`, delete the tag and tag the new
commit (step 5):

```powershell
git tag -d v0.11.25.1
git push --delete origin v0.11.25.1
```

If `publish` fails after the push to nuget.org, re-run the job; `--skip-duplicate` skips the version that is already
there.

## Updating miniaudio

1. Check out the new tag in `externals/miniaudio`.
2. Reset `PackageRevision` in `Xanadu.Audio.Miniaudio.Bindings.csproj` to 1. Remove the section "Breaking change
   in 0.11.25.2" from `Xanadu.Audio.Miniaudio/README.md`, the package README.
3. Run `generate` (it writes the new version to the bindings project's `Directory.Build.props`), then `native`.
4. Run the tests, then commit everything.
5. Release as above, from step 2.
