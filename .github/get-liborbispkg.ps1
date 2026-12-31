# Clones LibOrbisPkg (LGPL-3.0) next to the source and retargets it to .NET 8.
git clone --depth 1 https://github.com/maxton/LibOrbisPkg external/LibOrbisPkg
$p = 'external/LibOrbisPkg/LibOrbisPkg.Core/LibOrbisPkg.Core.csproj'
$x = Get-Content $p -Raw
$x = $x -replace '<TargetFramework>netcoreapp3.0</TargetFramework>', '<TargetFramework>net8.0</TargetFramework>'
Set-Content $p $x
git -C external/LibOrbisPkg rev-parse HEAD
