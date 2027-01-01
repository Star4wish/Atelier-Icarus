# Inbox

- [Atelier-Icarus / DSP 插件] `EnemyProto` 直接写 `proto.PrefabDesc` 会 CS1061（成员非公开可访问）；读 `CombatModuleID`/`PrefabDesc` 一律用 `GetType().GetField/GetProperty(Public|NonPublic|Instance)` 反射并容错，缺省输出 -1。
- [Atelier-Icarus / Core tests] 改了 `AlchemyRecipeCatalog` 草稿 `NoteZh` 文案后，tests 里旧的字符串断言（`尚未登记`）会失败；同步把目录边界断言改成新语义（产物已登记 + 仍为工程草稿）。
- C# out-var in `a && TryGet(out x)` chain: CS0165 unassigned when x used after expression — initialize x=null before the chain (Atelier-Icarus MultiPlanetStressSelfTest, 2027-01-01).
- [Atelier-Icarus / 远程供电] MultiPlanetStress remoteServe=0 两个根因：MpfSurface 把单位 centerDir 直接加米制偏移（应 centerDir*radius + fwd*along + right*along），且远程行星可能 windStrength=0（Vocano 无风）；选星改优先 windStrength>0.2 的非气态行星，日志加 rWind/rGenNet/rGenCap/rWsANet/rWsAServe 诊断。
- [Atelier-Icarus / Core tests] `ComponentPiece` 没有 `Width/Height` 属性（那是 `PanelTemplate` 的成员）；判断单格片形用 `piece.CellCount == 1`。
