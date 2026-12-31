# Inbox

- [Atelier-Icarus / DSP 插件] `EnemyProto` 直接写 `proto.PrefabDesc` 会 CS1061（成员非公开可访问）；读 `CombatModuleID`/`PrefabDesc` 一律用 `GetType().GetField/GetProperty(Public|NonPublic|Instance)` 反射并容错，缺省输出 -1。
- [Atelier-Icarus / Core tests] 改了 `AlchemyRecipeCatalog` 草稿 `NoteZh` 文案后，tests 里旧的字符串断言（`尚未登记`）会失败；同步把目录边界断言改成新语义（产物已登记 + 仍为工程草稿）。
