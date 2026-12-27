# Breaking changes

What games must change when they move to a new version of this package. Newest first. While the package is
`0.x`, a breaking change is a `minor` bump; list it here in the same pull request.

## 0.3.0

Needs Unity 6000.7 or newer. Upgrade the project first, or stay on the previous tag. No API was removed.

## 0.2.0

- Headset and controller poses no longer switch the scheme, and a Quest starts in the XR scheme. Code that
  expected the scheme to follow poses should listen to `SchemeChanged` for real device use only.
- Engine dependencies are declared in `package.json` (`3d-unity-core`, Input System, uGUI, XR module).

## 0.1.0

First release; nothing to migrate.
