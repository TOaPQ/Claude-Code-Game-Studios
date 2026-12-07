# Unity rig check (throwaway)

Checks whether `citizen_rigged.fbx` (민폐역 character, 25-bone DEF-* rig, 78 clips) imports as a valid Unity Humanoid.

1. Create an empty temp Unity project (not an existing game project).
2. Copy `citizen_rigged.fbx` to `Assets/RigCheck/` and `Editor/RigCheck.cs` to `Assets/Editor/`.
3. `Unity -batchmode -quit -projectPath <tmp> -executeMethod RigCheck.Run -logFile rigcheck.log`
4. Read `<tmp>/rigcheck_report.txt`.
