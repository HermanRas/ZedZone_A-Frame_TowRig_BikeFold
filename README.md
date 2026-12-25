# A-Frame Tow Bar & Folding Bike / A字拖车杆与折叠自行车

**Version 1.0.0** · ZED ZONE code mod (BepInEx 6 IL2CPP) · MIT License

![Hero](workshop/screenshots/01_hero.png)

---

## English

Two additions for life on the road with the RV:

- **A-Frame Tow Bar**: flat-tow a car behind a bigger vehicle, so you can take your runabout along with the motorhome.
- **Folding Bike**: fold a parked bicycle into an inventory item, carry it in the RV or your bag, and deploy it again wherever you need it.

### A-Frame Tow Bar

- **Craft** at the **Advanced Workbench**: Tow Hitch ×1, Iron Tube ×6, Iron Wire ×7. It takes 1.5× the Tow Hitch's crafting time and has the same research unlock as the Tow Hitch. It never appears in loot or shops.
- **Fit it** in the tow vehicle's **Tow Hitch** slot (for example the RV).
- **Couple:** reverse until the back of the tow vehicle is at the nose of the car you want to take, then press **J**. Press **J** again to uncouple. Stop the vehicle before uncoupling.
- **Weight rule:** you can only tow a vehicle that is **lighter** than the tow vehicle. The RV can tow a small car or a van, but a van cannot tow the RV. If a car is too heavy, the message shows both weights.
- Take corners wide: the towed car follows the tow bar.

### Folding Bike

- **Fold:** walk up to a parked bicycle. Its interaction card gets a **Fold [K]** row, next to Search and Ride. You can also just press **K** near it. The basket must be empty.
- **Folded Bicycle:** a 12×6 inventory item weighing 12 kg. It keeps the bike's size (Small, Medium or Large) and colour, and any custom name. Its icon is the game's own bicycle picture.
- **Unfold:** choose **Deploy** and place it like a sleeping bag, or drop it on open ground. It turns back into a rideable bicycle with an empty basket.
- Placing several in a row with right-click works. Each one unfolds where you put it.

### Keys

| Key | Action |
|-----|--------|
| **J** | Couple / uncouple the car behind the vehicle with the A-frame |
| **K** | Fold the nearest parked bicycle (same as the card's Fold row) |
| **F8** | Diagnostics. Writes nearby vehicle and bike details to `BepInEx\LogOutput.log`. Near a side-on bicycle it also refreshes the folded-bike icon from that bike |

All keys can be changed in the config.

### Requirements & installation

- **Steam Workshop:** requires the [ZED ZONE Code Mod Loader](https://steamcommunity.com/sharedfiles/filedetails/?id=3834614258).
  1. Exit the game and subscribe to the loader.
  2. Run `install.cmd` in `steamapps\workshop\content\1211600\3834614258\`.
  3. Subscribe to this mod and start the game from Steam.
- **Manual / GitHub release:** with the loader installed, unzip so you have `<game>\Mods\TowAndBike\TowAndBike.dll`.
- Windows x64 only. Multiplayer is untested.

### Configuration

Edit `BepInEx\config\local.zedzone.towandbike.cfg` while the game is closed. See `config.example.cfg` for every option. The main ones:

- **Recipe:** item ids and counts.
- **Tow:** `MaxTowRatio` (1.0 = only lighter vehicles), `HitchRange` and `BarLength`.
- **Folded bike:** size, weight, fold range, and the card Fold row (`FoldOnInteractCard`).
- **Deploy behaviour:** set `DeployUnfoldsDirectly = true` to make Deploy unfold the bike right beside you, skipping the placement preview.
- **Logging:** `LogDeploySteps` writes detailed `[deploy]` lines to the log. It is **off** in the Workshop build and **on** in the GitHub build.

### Before uninstalling

The A-frame and the folded bike are mod items. **Unfold all folded bikes and take the A-frame off your vehicles** before you remove the mod, or those items may disappear from your save. Keep a save backup.

### Bug reports

Please include the game version, the mod version, the steps to reproduce, and `BepInEx\LogOutput.log`. Copy the log **before** restarting the game, because it is overwritten on every launch. For bike problems, set `LogDeploySteps = true` first.

### Building from source

1. Put this repository at `<game>\ZedModKit\src\TowAndBike\`. The shared `ZedModKit\Directory.Build.props` comes with the loader.
2. Build with one of these:
   - `build-docker.ps1`: builds in Docker via WSL and installs to `Mods\TowAndBike`. Close the game first.
   - `package.ps1`: builds both flavours into `release\`.
   - `dotnet build -c Release` with the .NET 6+ SDK.
   - Add `-p:Flavor=Workshop` for the quiet-log Workshop build.

---

## 中文

为房车旅行加入两样东西：

- **A字拖车杆**：用大车平拖一辆小车，房车出行也能带上代步车。
- **折叠自行车**：把停着的自行车折叠成背包物品，放进房车或背包，需要时再展开。

### A字拖车杆

- **制作**：在**高级工作台**，需要拖车钩×1、铁管×6、铁丝×7。制作时间为拖车钩的1.5倍，与拖车钩共用科技解锁条件。不会出现在战利品或商店中。
- **安装**：装在牵引车的**拖车钩**槽位（例如房车）。
- **连接**：倒车，让牵引车尾部靠近要带走的车的车头，按 **J** 连接。再按 **J** 断开（断开前先停车）。
- **重量规则**：只能拖**比牵引车轻**的车辆。房车可以拖小轿车或面包车，面包车拖不动房车。太重时会提示双方的重量。
- 转弯请拐大弯，被拖的车会跟着拖车杆走。

### 折叠自行车

- **折叠**：走到停着的自行车旁，互动菜单里会多出 **Fold [K]**（与“搜索”“骑行”并列），也可以直接按 **K**。车筐必须是空的。
- **折叠自行车**：12×6格，重12公斤。保留自行车的尺寸（小/中/大）、颜色和自定义名字，图标使用游戏自带的自行车图像。
- **展开**：选择**部署**，像睡袋一样摆放（或丢在空地上），就会变回可以骑的自行车，车筐是空的。
- 可以用右键连续摆放多辆，每辆都会在摆放的位置展开。

### 按键

| 按键 | 功能 |
|------|------|
| **J** | 连接或断开装有A字拖车杆的车后方的车辆 |
| **K** | 折叠最近的自行车（与互动菜单的 Fold 相同） |
| **F8** | 诊断信息，写入 `BepInEx\LogOutput.log`。在横向停放的自行车旁按下时，还会用这辆车更新折叠自行车的图标 |

所有按键都可以在配置文件中修改。

### 前置与安装

- **创意工坊**：必须先安装 [ZED ZONE 代码模组加载器](https://steamcommunity.com/sharedfiles/filedetails/?id=3834614258)。
  1. 退出游戏，订阅加载器。
  2. 运行 `steamapps\workshop\content\1211600\3834614258\` 里的 `install.cmd`。
  3. 订阅本模组，从 Steam 启动游戏。
- **手动 / GitHub 版本**：装好加载器后，解压到 `<游戏目录>\Mods\TowAndBike\TowAndBike.dll`。
- 仅支持 Windows x64，联机未测试。

### 配置

退出游戏后编辑 `BepInEx\config\local.zedzone.towandbike.cfg`，全部选项见 `config.example.cfg`。主要选项：

- **配方**：物品ID和数量。
- **拖车**：`MaxTowRatio`（1.0 = 只能拖更轻的车）、`HitchRange`、`BarLength`。
- **折叠自行车**：尺寸、重量、折叠距离、互动菜单的 Fold 选项（`FoldOnInteractCard`）。
- **部署方式**：设置 `DeployUnfoldsDirectly = true` 后，部署会直接在身边展开，不显示摆放预览。
- **日志**：`LogDeploySteps` 会在日志中写入详细的 `[deploy]` 记录。创意工坊版默认**关闭**，GitHub 版默认**开启**。

### 卸载前

A字拖车杆和折叠自行车是模组物品。移除模组前，请**展开所有折叠自行车，并从车辆上拆下A字拖车杆**，否则这些物品可能从存档中消失。请保留存档备份。

### 问题反馈

请附上游戏版本、模组版本、复现步骤，以及 `BepInEx\LogOutput.log`。请在**重启游戏前**复制日志，因为每次启动都会覆盖它。自行车相关的问题，请先开启 `LogDeploySteps = true`。

### 从源码构建

1. 把本仓库放到 `<游戏目录>\ZedModKit\src\TowAndBike\`（共享的 `ZedModKit\Directory.Build.props` 由加载器提供）。
2. 用以下任一方式构建：
   - `build-docker.ps1`：通过 WSL 在 Docker 中构建，并安装到 `Mods\TowAndBike`（先关闭游戏）。
   - `package.ps1`：把两个版本都构建到 `release\`。
   - `dotnet build -c Release`（需要 .NET 6+ SDK）。
   - 加上 `-p:Flavor=Workshop` 即为日志静默的创意工坊版。
