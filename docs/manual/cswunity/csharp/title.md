---
manual-classification: public
---

# About this manual {.unnumbered}

The CSWUnity C# Programmer's Manual describes CSWUnity, the Unity Engine
realization of CSW. CSWUnity streams CSW and GizmoSDK maps into a Unity scene
and moves the Unity camera with the CSW navigator. It is delivered as the Unity
package `com.saab.csw`, whose C# API is in the namespaces `CSW.Unity` and
`CSW.Unity.StreamingMap`, and as the Unity project `projects/CSWUnity` with the
CSWReference viewer.

The manual is for programmers who build Unity applications on CSW. It explains
the classes and the ways of working: how the packages are installed, how a map
is streamed into GameObjects and meshes, how coordinates are converted between
GizmoSDK and Unity, how the CSW navigator drives the camera, and how an
application extends the Unity layer with its own input, camera and object
handling. The CSWReference viewer is the running example throughout.

CSWUnity is a thin, engine-specific layer. The engine-neutral classes that it
wraps are described in their own manuals, which this manual refers to by title:

- the *CSW C# Programmer's Manual* in the CSW repository, for the overview of
  CSW and its platform initialization;
- the *CSW.Navigation C# Programmer's Manual* and the *cswNavigation C++
  Programmer's Manual* in the CSW repository, for `CSW.Navigator`,
  `CSW.Observer`, `CSW.Input`, the motion models and `CSW.SurfaceQuery`;
- the *CSW.SceneManager C# Programmer's Manual* and the *cswSceneManager C++
  Programmer's Manual* in the CSW repository, for `CSW.SceneManager`, its
  loaders, commands and managed delegates; and
- the GizmoSDK programmer's manuals, in particular the *gzCoordinate C#
  Programmer's Manual*, for `GizmoSDK.Coordinate` and the position types.

Unity scripts are compiled only by the Unity Editor, so the manual build cannot
compile examples. Every code excerpt in this book is instead a named region of
the real project sources, the runtime package and the CSWReference viewer, and
the build fails when a region disappears. Free-standing snippets are marked as
sketches.
