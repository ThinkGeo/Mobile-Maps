# AGENTS.md (thinkgeo-mobile-maps)

Repository root: `.`

## 1) Path Convention

- Use repository-relative paths in this file and command examples.

## 2) Common Solutions

- `HowDoISample/HowDoISample.sln`
- `quick-start-guide/QuickStartGuide_Maui/MauiSample.sln`

## 3) Main Areas

- How Do I samples: `HowDoISample`
- Quick start content: `quick-start-guide`

## 4) Typical Validation

- Build the impacted solution.
- Run on the intended target platform(s).
- Verify map rendering and gesture behavior on affected pages.

## 5) Release Tags

- A release tag is the plain version number, without `v`: `15.1.0`, not `v15.1.0`. It matches the ThinkGeo package version and the thinkgeosdk tags.
- It is an annotated tag (`Finish 15.1.0`) on master's `Finish 15.1.0` merge, as git-flow's release finish makes it.
- No tag has a `v`. `v15.0.1` is kept only because master's README links to it; delete it once master's README links to `15.0.1`.
- `13.1.0` and `15.1.2` mark the gallery as released to the App Store and Google Play. `15.1.2` is the app's version, on ThinkGeo 15.1.0, not a package version.
