# EF Core Migration 操作說明

> 本專案每個模組各有一個 DbContext、自己的 schema 和自己的 migration。
> 以下指令都在**專案根目錄**（`HrSystem.slnx` 所在的資料夾）執行。

## 目錄
1. [模組與 DbContext 對照](#1-模組與-dbcontext-對照)
2. [事前準備](#2-事前準備)
3. [新增 migration](#3-新增-migration)
4. [檢查產生的檔案](#4-檢查產生的檔案)
5. [移除 migration](#5-移除-migration)
6. [套用到資料庫](#6-套用到資料庫)
7. [查看 migration 狀態](#7-查看-migration-狀態)
8. [退回到之前的 migration](#8-退回到之前的-migration)
9. [重建開發用的資料庫](#9-重建開發用的資料庫)
10. [正式環境](#10-正式環境)
11. [注意事項](#11-注意事項)
12. [常見問題](#12-常見問題)

---

## 1. 模組與 DbContext 對照

| 模組 | `--project` | `--context` | schema |
|---|---|---|---|
| Organization | `src/Modules/Organization/Organization.Core` | `OrganizationDbContext` | `organization` |
| Attendance | `src/Modules/Attendance/Attendance.Core` | `AttendanceDbContext` | `attendance` |

兩個模組共用同一個資料庫（連線字串 `ConnectionStrings:HrSystem`），但：

- 資料表放在各自的 schema。
- migration 紀錄放在各自 schema 的 `__EFMigrationsHistory`，互不干擾。
- 模組之間不建立外鍵。

所以**每個指令都要指定是哪個模組**。下面的範例以 Attendance 為例，操作 Organization 時，把 `--project` 和 `--context` 換成上表對應的值。

---

## 2. 事前準備

### 安裝 dotnet-ef 工具

```powershell
dotnet tool install --global dotnet-ef
```

已經安裝過的話，更新到最新版：

```powershell
dotnet tool update --global dotnet-ef
```

確認版本：

```powershell
dotnet ef --version
```

工具版本最好和專案的 EF Core 套件版本相同（目前是 10.0.15）。工具版本比較舊時，執行指令會出現版本較舊的警告，通常還是能用，但建議更新。

### 啟動 LocalDB

開發環境使用 SQL Server LocalDB。需要連線資料庫的指令（套用、查看狀態、刪除資料庫）執行前，先確認它已經啟動：

```powershell
sqllocaldb start MSSQLLocalDB
```

新增或移除 migration 只需要建置專案，不需要連線資料庫。

---

## 3. 新增 migration

修改 entity 或 DbContext 的設定之後，執行：

```powershell
dotnet ef migrations add AddLeaveApplicationRowVersion --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext --output-dir Migrations
```

### 參數說明

| 參數 | 意思 |
|---|---|
| `AddLeaveApplicationRowVersion` | migration 的名稱，描述**這次改了什麼**。產生的檔名前面會加上時間戳記 |
| `--project` | migration 檔案放在哪個專案，也就是 DbContext 所在的專案 |
| `--startup-project` | 用哪個專案**啟動**，以取得設定（連線字串）和 DI。固定是 `src/HrSystem.Host` |
| `--context` | 要產生哪一個 DbContext 的 migration |
| `--output-dir` | 放在專案的 `Migrations` 資料夾，和之前的 migration 放在一起 |

執行時會先建置 Host，所以**程式必須能建置成功**。

### 命名方式

用「動詞 + 對象」描述這次的變更，例如：

- `AddLeaveApplicationRowVersion`
- `AddEmployeeDepartment`
- `RenameShiftAssignmentNote`

一個 migration 只做一件事，之後查歷史或退回時比較容易理解。

---

## 4. 檢查產生的檔案

每次新增 migration 會產生或修改三個檔案：

| 檔案 | 內容 | 要不要看 |
|---|---|---|
| `<時間戳記>_<名稱>.cs` | `Up()`：套用時執行的內容；`Down()`：退回時執行的內容 | **一定要看** |
| `<時間戳記>_<名稱>.Designer.cs` | 這個 migration 當時的模型快照 | 不用手動修改 |
| `<DbContext 名稱>ModelSnapshot.cs` | 目前最新的模型，下次新增 migration 時拿來比對 | 不用手動修改 |

**檢查 `Up()` 是否只包含你預期的變更。** 如果出現沒有預期的 `DropColumn`、`DropTable`、`RenameColumn`，或改到其他資料表，代表模型和你想的不一樣，**不要套用**，先移除 migration（見第 5 節），修正模型後再重新產生。

特別注意：

- **改名**：EF 有時會把改名判斷成「刪除舊欄位、新增新欄位」，這會**遺失資料**。看到 `DropColumn` 搭配 `AddColumn` 時，要確認是否應該改成 `RenameColumn`。
- **改型別**：例如 int 改成 string，EF 只會改欄位型別，不會轉換資料內容，需要的話要在 migration 裡自己寫 SQL。

---

## 5. 移除 migration

**還沒套用到資料庫之前**，可以移除最後一個 migration：

```powershell
dotnet ef migrations remove --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

它會刪除 migration 檔案，並把 ModelSnapshot 還原成上一個狀態。

- **不要手動刪除 migration 檔案**：ModelSnapshot 不會跟著還原，下次產生的 migration 就會錯。
- **已經套用到資料庫**時，`remove` 會拒絕執行。先把資料庫退回上一個 migration（見第 8 節）再移除。
- **已經推送或合併給別人**的 migration 不要移除或修改，改成新增一個修正用的 migration。

---

## 6. 套用到資料庫

### 方式一：啟動 Host（開發環境）

`src/HrSystem.Host/Program.cs` 在 **Development** 環境啟動時，會對兩個 DbContext 執行 `MigrateAsync()`。所以直接啟動 Host，就會自動套用所有尚未執行的 migration；資料庫不存在時也會自動建立。

### 方式二：手動套用

不想啟動整個網站、只想更新資料庫時：

```powershell
dotnet ef database update --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

這只會套用指定模組的 migration。兩個模組都有新的 migration 時，要各執行一次。

---

## 7. 查看 migration 狀態

```powershell
dotnet ef migrations list --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

已經套用的 migration 會正常列出，還沒套用的後面會標示 `(Pending)`。無法連線資料庫時，只會列出 migration，不會顯示是否已套用。

---

## 8. 退回到之前的 migration

在 `database update` 後面加上**要退回到的 migration 名稱**，會依序執行之後每個 migration 的 `Down()`：

```powershell
dotnet ef database update InitialCreate --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

退回所有 migration，也就是刪除這個模組的所有資料表：

```powershell
dotnet ef database update 0 --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

注意：`Down()` 會刪除欄位或資料表，**裡面的資料也會一起刪除**。

---

## 9. 重建開發用的資料庫

想從空的資料庫重新開始時，刪除整個資料庫，下次啟動 Host 就會重新建立：

```powershell
dotnet ef database drop --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

- 會先詢問是否確定，加上 `--force` 可以略過詢問。
- 兩個模組共用同一個資料庫，所以這會**刪除整個 `HrSystem` 資料庫**，包含 Organization 的資料。用哪個 `--context` 執行都一樣。
- 同一個 LocalDB 執行個體上的其他資料庫不受影響。
- **只能用在開發環境。**

---

## 10. 正式環境

開發環境啟動時自動套用 migration，但**正式環境不要這樣做**：多台伺服器同時啟動時，可能同時修改資料庫；而且應用程式的帳號也不應該有修改資料表結構的權限。

正式環境應該在部署流程中執行 migration，常見的做法有：

### 產生 SQL script，交給 DBA 或部署流程執行

```powershell
dotnet ef migrations script --idempotent --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext --output attendance-migrations.sql
```

`--idempotent` 會讓 script 先檢查每個 migration 是否已經套用過，所以不管資料庫目前在哪個版本，都可以安全地執行。

只產生某一段範圍的 script（從 `InitialCreate` 之後，到 `AddLeaveApplicationRowVersion`）：

```powershell
dotnet ef migrations script InitialCreate AddLeaveApplicationRowVersion --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext
```

### 產生 migration bundle

bundle 是一個可以直接執行的檔案，部署時執行它就會套用 migration，不需要在伺服器上安裝 .NET SDK 或 dotnet-ef（但仍需要 .NET runtime，除非加上 `--self-contained`）：

```powershell
dotnet ef migrations bundle --project src/Modules/Attendance/Attendance.Core --startup-project src/HrSystem.Host --context AttendanceDbContext --output attendance-migrations.exe
```

兩個模組要各自產生，部署時也要各自執行。

---

## 11. 注意事項

1. **每個指令都要指定 `--context`。** 少了它，EF 會因為找到多個 DbContext 而失敗，或是套用到錯誤的模組。
2. **產生之後一定要看 `Up()`。** 尤其是改名、改型別、刪除欄位，確認不會遺失資料。
3. **不要手動刪除或修改 migration 檔案**，用 `migrations remove`。
4. **已經推送或合併的 migration 不要修改**，新增一個修正用的 migration。別人的資料庫可能已經套用過舊的版本。
5. **migration 檔案要和程式碼一起提交**，包含 `.Designer.cs` 和 `ModelSnapshot.cs`。
6. **多人同時新增 migration 時**，合併後 `ModelSnapshot.cs` 可能會衝突。處理方式：保留對方的 migration，移除自己的，合併程式碼後再重新產生自己的 migration。
7. **欄位順序**：`AttendanceDbContext` 用 `HasColumnOrder` 指定了欄位順序，只影響建立資料表時的順序。對已經存在的資料表新增欄位時，新欄位一律加在最後面。

---

## 12. 常見問題

### `Build failed.`

`dotnet ef` 會先建置 Host，程式有編譯錯誤時就會失敗。先執行 `dotnet build` 看錯誤訊息。

### `More than one DbContext was found.`

忘了加 `--context`。

### `The name 'XXX' is used by an existing migration.`

已經有同名的 migration。換一個名稱，或是先移除舊的。

另一種可能是加了 `--no-build`：工具使用的是舊的建置結果，裡面還有已經刪除的 migration。拿掉 `--no-build` 重新執行。

### 警告：`The order of column '…' was ignored.`

對已經存在的資料表新增欄位時，`HasColumnOrder` 不會生效，新欄位一律加在最後面（見第 11 節第 7 點）。這只是提醒，不影響結果，可以忽略。

### 連線 LocalDB 失敗：`Error occurred during LocalDB instance startup`

LocalDB 沒有啟動，或啟動失敗。先執行 `sqllocaldb start MSSQLLocalDB`；還是失敗的話，強制停止後再啟動：

```powershell
sqllocaldb stop MSSQLLocalDB -k
```

```powershell
sqllocaldb start MSSQLLocalDB
```

### 啟動 Host 時，套用 migration 失敗：資料表已經存在

資料庫裡已經有這個資料表，但 `__EFMigrationsHistory` 裡沒有對應的紀錄。常見的原因是 migration 被刪除後重新產生，名稱或時間戳記不同了。開發環境可以直接重建資料庫（見第 9 節）。
