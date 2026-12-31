## ビルドとテスト

.NET 10 SDK でプロジェクトのルートから実行します。初回のビルドでは NuGet から .NET Framework の参照アセンブリを取得します。

```sh
dotnet build src/ZuruiPointer.csproj -c Release -warnaserror
dotnet run --project tests/Checks.csproj -c Release -- src/bin/Release/net48/PointerAssist.exe
```

配布対象は `src/bin/Release/net48/PointerAssist.exe` です。アプリは Windows 11 向けで、実行時に .NET 10 SDK は不要です。

テストは入力時刻と送信結果を模擬し、座標の正規化、Windows の入力構造体のサイズ、生成された EXE のヘッダーと参照アセンブリも検査します。実機確認の手順は README.md にあります。
