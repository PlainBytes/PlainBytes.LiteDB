# LiteDB Studio

LiteDB Studio is a desktop app for Windows, Linux and macOS that opens LiteDB files. You can run any SQL statement the engine supports. You can also do most tasks without SQL: browse and edit documents, manage collections and indexes, upload and preview stored files, change database settings, and import and export JSON and CSV. It follows your system's light or dark theme.

This is our own Studio for this fork, built on `PlainBytes.LiteDB`. It is not the LiteDB Studio that upstream LiteDB lists.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="img/studio/sql-editor-dark.png">
  <img src="img/studio/sql-editor-light.png" alt="LiteDB Studio with shop.db open in the sidebar, a SQL tab that selects active customers by name, and the 18 matching documents in a grid below the editor.">
</picture>

## Download

Each [GitHub release](https://github.com/PlainBytes/PlainBytes.LiteDB/releases) has a self-contained zip for each platform. They include the .NET runtime, so you don't need to install .NET.

| Platform | Zip | Executable |
| --- | --- | --- |
| Windows, x64 | `PlainBytes.LiteDB.Studio-<version>-win-x64.zip` | `PlainBytes.LiteDB.Studio.exe` |
| Linux, x64 | `PlainBytes.LiteDB.Studio-<version>-linux-x64.zip` | `PlainBytes.LiteDB.Studio` |
| macOS, Apple silicon | `PlainBytes.LiteDB.Studio-<version>-osx-arm64.zip` | `PlainBytes.LiteDB.Studio` |

Each zip holds one folder with the same name as the zip. Unzip it anywhere and keep the folder together, because the executable needs the files next to it.

## Run

The builds are not signed, so Windows and macOS ask you to confirm before they run the app for the first time.

### Windows

1. Unzip the folder and open it.
2. Double-click `PlainBytes.LiteDB.Studio.exe`.
3. If SmartScreen says it protected your PC, select **More info**, then **Run anyway**.

### macOS

1. Unzip the folder.
2. Clear the quarantine flag that macOS puts on downloaded files, then start the app:

   ```sh
   xattr -dr com.apple.quarantine PlainBytes.LiteDB.Studio-<version>-osx-arm64
   ./PlainBytes.LiteDB.Studio-<version>-osx-arm64/PlainBytes.LiteDB.Studio
   ```

### Linux

1. Unzip the folder.
2. If running it says permission denied, your unzip tool dropped the executable bit. Set it again:

   ```sh
   chmod +x PlainBytes.LiteDB.Studio-<version>-linux-x64/PlainBytes.LiteDB.Studio
   ```

3. Run the executable:

   ```sh
   ./PlainBytes.LiteDB.Studio-<version>-linux-x64/PlainBytes.LiteDB.Studio
   ```

### From source

Install the .NET 10 SDK, clone the repository and run the app from its root:

```sh
dotnet run --project PlainBytes.LiteDB.Studio
```

The library also builds for .NET 11. If you have only the .NET 10 SDK, set `LiteDbTargetFrameworks` first:

```sh
export LiteDbTargetFrameworks=net10.0
```

## Open a database

Choose **File > Open database…** (Ctrl+O) or **File > New database…** (Ctrl+N), with Cmd instead of Ctrl on macOS. The same dialog does both, with every connection option:

- **Password** opens an encrypted file, or encrypts a new one. Leave it empty for a file without a password.
- **Direct** or **Shared** connection. Shared lets other programs use the file at the same time, but runs more slowly and has no explicit transactions.
- **Open read-only** opens an existing file without writing to it.
- **Upgrade a file from LiteDB 4** converts an old file when it opens.
- **Rebuild the file if it is damaged** lets the engine repair the file when it opens.
- **Collation culture**, **Compare options** and **Initial size** apply to a new file only. Type a culture, such as `en-US`, and choose how text compares, such as **Ignore case** or **Ignore accents**. The initial size is a multiple of 8 KB.

The dialog lists your 10 most recent files with the options you used, but never the password. You can open several databases at once. Each one appears in the sidebar with its collections and, under **System collections**, its system collections, such as `$cols`. Right-click a database for **Refresh** and **Close database**.

Collections, queries and files open in tabs. Choose **File > Close tab** (Ctrl+W), or Cmd+W on macOS, to close the active one.

Dialogs work from the keyboard. Enter chooses the main button, such as **Open** or **Import**, also from a check box or an option, but starts a new line in a box for several lines, such as a query. Space changes the check box or option. Esc cancels. Enter alone never deletes, replaces or rolls back anything: such a dialog starts on the button that keeps things as they are.

## Run SQL

Choose **File > New query**, or **Open SQL editor** on a database or collection, to open a SQL tab on that database. On a collection, the tab starts with a query for its first documents. The editor highlights LiteDB SQL.

- Press F5, or choose **Query > Run**, to run the selection, or every statement when nothing is selected.
- Press Ctrl+Enter, Cmd+Enter on macOS, to run the statement at the caret.
- Type JSON in the **Parameters** box. An array such as `[1, "x"]` binds `@0` and `@1`. An object such as `{"name": "x"}` binds `@name`.
- Press Ctrl+Space for completion. It offers keywords, functions, collection names and field names sampled from the collection's documents. It also opens as you type a word.

Each statement of a run gets its own result in the list under the editor. Show a result as a grid, JSON or text. For an `EXPLAIN`, the **Plan** view shows the query plan. A statement keeps at most 1,000 documents. When a statement fails, the error says why and the editor underlines where.

On a direct connection, each tab has its own transaction. After `BEGIN`, the tab shows **In transaction**, and other tabs don't see its changes until you `COMMIT`. When you close a tab with an open transaction, the Studio asks before it rolls the transaction back.

Turn on **History** to see the queries you ran on this database, newest first. Select a query and choose **Run again**, or double-click it or press Enter, to run it again. Choose **Insert** to put it into the editor. The history keeps 200 queries for each database and survives a restart.

Choose **File > Open script…**, **Save script** (Ctrl+S) or **Save script as…** (Ctrl+Shift+S) to work with `.sql` files, with Cmd instead of Ctrl on macOS. The tab takes the file's name, and the Studio asks before it closes a tab with unsaved changes.

## Browse a collection

Double-click a collection, or select it and press Enter, to open it. Page through its documents 50, 100, 500 or 1,000 at a time. Narrow them with a filter expression such as `$.age > 30`, and sort them by an expression such as `$.name`, ascending or descending. Show the documents as a grid or as JSON.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="img/studio/collection-browser-dark.png">
  <img src="img/studio/collection-browser-light.png" alt="The customers collection open in a tab, with filter and sort boxes, Insert, Edit and Delete buttons, and its documents in a grid of name, email, city, country, tier and active.">
</picture>

- **Insert** and **Edit** open a JSON editor. The Studio refuses text that isn't one valid document and tells you why. To edit a document, you can also double-click its row or press F2.
- **Delete** removes the selected documents after you confirm.
- **Indexes** lists the collection's indexes. **Create index…** takes a name, an expression such as `LOWER($.email)` and whether to refuse duplicate values. **Drop index…** drops any index except `_id`.
- Right-click a database for **Create collection…**, and a collection for **Rename collection…** and **Drop collection…**.

On a read-only database, every write action is turned off.

## Store files

LiteDB keeps files in a file storage: a `_files` collection for the file details and a `_chunks` collection for the content. Right-click `_files` or `_chunks` and choose **Open file storage**. To open a storage with another prefix, or to start a new one, right-click the database and choose **Open file storage…**.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="img/studio/file-storage-dark.png">
  <img src="img/studio/file-storage-light.png" alt="The file storage of shop.db with two files listed, welcome.txt selected, and its text shown in the preview pane.">
</picture>

- **Upload files** adds one or more files, with progress.
- **Download file** saves the selected file.
- **Edit metadata** edits the file's metadata as JSON.
- **Delete files** removes the selected files and their chunks after you confirm.

The preview shows the first 64 KB of a text, JSON or XML file, and images up to 16 MB whole.

## Change database settings

Right-click a database and choose **Show properties**.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="img/studio/properties-dark.png">
  <img src="img/studio/properties-light.png" alt="The properties tab of shop.db, showing its file and collation, and fields for user version, timeout, size limit and checkpoint size.">
</picture>

- Edit the user version, timeout, size limit, checkpoint size and whether dates read as UTC. **Save changes** writes only the values you changed, and **Discard changes** puts back the values read from the file.
- **Run checkpoint** writes the log into the data file. It is also in the database's right-click menu.
- Right-click a database and choose **Rebuild database…** to rebuild the file. Keep its password, set a new one or remove it, and keep or change its collation. You can add an error report: data the rebuild can't read goes into a `_rebuild_errors` collection. The database closes with its tabs while it rebuilds, and opens again when it's done.

A read-only database shows its settings, but you can't change them, run a checkpoint or rebuild it.

## Read system collections

Double-click a collection under **System collections**, such as `$cols`, `$indexes` or `$database`, to read it in a read-only tab of up to 1,000 rows. Some take a parameter. Type it above the rows, then choose **Load documents** or press Enter:

- `$query` takes a SELECT and shows its result.
- `$file` takes the full path of a `.json` or `.csv` file and shows its contents.
- `$dump` and `$page_list` take an optional page ID. Leave it empty for every page.

## Import and export

Right-click a collection or a system collection and choose **Export collection…**, or choose **Tools > Export query…** to export the result of one SELECT, with no row limit. Pick JSON or CSV, the file and its encoding. JSON can indent the documents. CSV takes a delimiter (comma, semicolon, tab or vertical bar) and can name the fields in its first line.

Right-click a database or a collection and choose **Import file…**, or choose **Tools > Import file…**. Pick the file, its format and encoding. For CSV, choose the delimiter and whether the first line names the fields, or type the field names. Import into a new collection or an existing one. **Preview file** shows the first documents before you import.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="img/studio/import-dark.png">
  <img src="img/studio/import-light.png" alt="The import dialog with suppliers.csv chosen as CSV, a new collection named suppliers, and a preview of the first five of its six documents.">
</picture>

Documents without an `_id` get a new ObjectId. An import is one insert: if one document fails, such as on a duplicate `_id`, none of them are kept.

## Limits

Some limits come from the engine, and some are choices the Studio makes to keep your data safe.

- Parameters don't bind in `INSERT … VALUES`. Use them in other statements, such as `WHERE` clauses.
- A shared connection has no explicit transactions. A run with `BEGIN`, `COMMIT` or `ROLLBACK` is refused, also inside a `$query` string. Open the file with a direct connection to use transactions.
- The `$query` tab and an exported query only read. The query must be one SELECT, without a nested `$query` and without `INTO`. To read a field named `into`, write it as a path such as `$.into`.
- The query history never keeps parameters, or SQL that may carry a password: a `REBUILD` statement, or the word `password` anywhere outside comments. Other text in a query is kept as you typed it.
- The Studio never stores a database password, in the recent files or anywhere else.
- JSON keeps every BSON type. Doubles keep at most 9 decimals, and NaN and infinities become null.

CSV keeps flat values only:

- The header comes from the first document. Fields that only later documents have are dropped.
- Header names are written without quotes.
- Strings are written JSON-escaped, so quotes, backslashes and line breaks in them don't read back as they were.
- Nested documents, arrays, nulls and missing fields are written as `null`.
- Every value reads back as a string.
- The engine drops a last row that has no line break after it. The Studio adds one on export and before import, so no row is lost.
