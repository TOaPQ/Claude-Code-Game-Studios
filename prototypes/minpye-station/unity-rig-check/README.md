# Unity rig check (throwaway)

Checks whether `citizen_rigged.fbx` (민폐역 character, 25-bone DEF-* rig, 78 clips) imports as a valid Unity Humanoid.

1. Create an empty temp Unity project (not an existing game project).
2. Copy `citizen_rigged.fbx` to `Assets/RigCheck/` and both files in `Editor/` to `Assets/Editor/`.
3. `Unity -batchmode -quit -projectPath <tmp> -executeMethod RigCheck.Run -logFile rigcheck.log`
4. Read `<tmp>/rigcheck_report.txt`.

`Editor/MinpyeRigImport.cs` is also the import helper for a real project: Unity's automatic mapping
skips `DEF-shoulder.L/R`, so 52 clips warn that shoulder rotation is discarded. Select the FBX and run
**Tools > Minpye > Fix Humanoid Mapping** to map them (24 human bones, no warnings).
