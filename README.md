# FixPoint - Assignment 2 Documentation

FixPoint is a Windows Forms desktop application for a computer maintenance center. It manages customers, devices, technicians, repair orders, invoices, and payments using SQLite. This document consolidates the implementation notes and submission guidance for the Assignment 2 tasks in one place.

> **Assignment brief note:** Assignment 2 criteria P9-P13, M2-M4, and D2 are mapped below against the implemented features. User-evaluation and live-demonstration evidence must still be recorded from actual sessions and must not be inferred from the implementation.

## Project setup

### Default login

On first run, the application creates default accounts:

| Username | Password | Role |
|---|---|---|
| `admin` | `Admin@123` | Admin |
| `cashier` | `Emp@123` | cashier |
| `tech` | `Tech@123` | Technician |

Passwords are hashed before they are stored.
On later starts, missing default accounts are added and built-in account roles are corrected without changing existing passwords. Existing `employee` accounts are renamed to `cashier`; if both accounts already exist, the old `employee` account is disabled without deleting its record.

### Persistent database

The SQLite database is stored at:

`%LOCALAPPDATA%\FixPoint\fixpoint.db`

SQLite is the source of truth for saved customer, device, technician, repair, invoice, and payment records. The in-memory data structures described below support the current interface and do not replace persistent storage.

### Requirements and run

- Windows with the **.NET 11 SDK** installed (the project targets `net11.0-windows`; developed and built with SDK 11.0.100).
- From the project folder:

```powershell
dotnet run --project .\FixPoint.csproj
```

## Original Assignment 1 features

- Login and role-aware access.
- Dashboard with operational statistics.
- Customer, device (cascading type/brand/model dropdowns), and technician management.
- Automatic Pending invoice when a repair is completed.
- Repair-order lifecycle tracking and search.
- Invoice generation, preview, and printing. When a repair reaches **Completed**, a Pending invoice is created automatically (no duplicates); completed/delivered orders missing an invoice are backfilled on startup and when Invoices opens. The Generate Completed Invoices command remains as a manual fallback.
- Payment recording with remaining-balance validation.
- Repair lifecycle drawing using GDI+.
- SQLite persistence.

## Assignment 2 - Task 1: Data Structures

### Objective

Choose data structures that fit FixPoint's information and demonstrate adding, searching, displaying, updating, and processing repair orders.

### Information managed

FixPoint manages customers, devices, technicians, repair orders, invoices, and payments. The added structures focus on repair orders and their workflow.

### Structures and reasons

| Structure | Use in FixPoint | Why it fits | Lifetime |
|---|---|---|---|
| `List<RepairOrderSummary>` | Holds repair summaries loaded from SQLite. The Repairs grid displays the list and search filters it by order ID, customer, serial number, or status. | Supports ordered display, iteration, filtering, and locating a selected record. | Rebuilt when repair data is refreshed. |
| `Queue<int>` | Holds IDs for orders in `Received` status. If no repair is selected, “Process Next” starts the oldest order and assigns the selected technician; after that, selecting an order lets the same button advance it through the next lifecycle stages. | FIFO (first in, first out) models a waiting queue. Orders are sorted by received date and then order ID. | Rebuilt from current database records; not persistent. |
| `Stack<int>` | Stores previously selected order IDs. “Previous Viewed” returns to the most recently viewed order if it is still visible in the current results. | LIFO (last in, first out) fits backward navigation through recent selections. | Current application session only. |

### Demonstrated operations

| Operation | FixPoint example | Result |
|---|---|---|
| Add | Create a repair order with a selected customer and device and a problem description. | The order is saved in SQLite; the in-memory list and queue are refreshed. |
| Search | Search repair orders by ID, customer name, serial number, or status. | Matching orders are displayed in the Repairs grid. |
| Display | Select an order in the grid. | The selected order's details appear in the form. |
| Update | Edit repair details or a permitted lifecycle state. | SQLite is updated and the list and queue are reloaded. |
| Process | Select a repair and click “Next: <status>” to advance it; with no repair selected, click “Process Next Waiting.” | Advances the selected order one valid stage, or starts the oldest `Received` order and assigns the selected technician. Delivery still requires a fully paid invoice. |
| Navigate | Select orders and click “Previous Viewed.” | The most recently selected earlier order is selected again, when it is visible in the current results. |

Every new repair order is created in the `Received` state; the status selected in the form cannot bypass the repair lifecycle.

Queue processing uses a conditional database update and checks the number of affected rows. A stale waiting item is not reported as successfully processed; the queue is refreshed instead.

### Evidence to capture

1. Add an order and show it in the Repairs grid.
2. Search by ID, customer, serial number, and status.
3. Select an order and show its details.
4. Create two waiting orders with different received dates and demonstrate FIFO processing.
5. Demonstrate navigation back through previously selected orders.
6. Refresh or reopen the application to show that repair records persist in SQLite while the navigation history is session-only.

## Assignment 2 - Task 2: File Handling and Persistent Data

### Objective and format

Operational data remains in the existing SQLite database because FixPoint stores related records with foreign-key, uniqueness, and value constraints. The application uses `.db` SQLite files for backup and restore. CSV can suit flat reports and JSON can suit structured interchange, but neither replaces the primary database in this implementation.

### File operations

| Operation | FixPoint behavior |
|---|---|
| Open | “File > Restore Database” opens a file-selection dialog for a `.db` backup. |
| Read | The selected database is opened read-only and checked with SQLite's integrity check. Required FixPoint tables are verified before restoring. |
| Write | “File > Backup Database” writes a consistent SQLite snapshot to the path selected by the user. |
| Save | Normal application changes continue to save in the local SQLite database. A backup is saved to the chosen destination. |
| Close | Database connections are disposed after each operation. |
| Restore | The user confirms replacement; the selected database is validated, restored using SQLite's backup API, and the application data is reloaded. |

### Error handling

- Cancelling a file dialog or declining restore confirmation leaves current data unchanged.
- Missing, inaccessible, corrupt, or incomplete backup files produce an error instead of a success message.
- A restore file must pass SQLite's integrity check and contain the expected FixPoint tables.
- The live database cannot be selected as its own backup or restore source.
- SQLite or file-system failures are reported to the user.

### Evidence to capture

1. Save a record and demonstrate that it remains after refreshing the data.
2. Create and locate a `.db` backup.
3. Restore a valid backup after confirmation and show refreshed forms.
4. Try an invalid database and show it is rejected.
5. Cancel a restore and show current data remains unchanged.

## Assignment 2 - Task 3: Windows Forms and Controls

### Existing forms and their roles

| Form or workspace | Main controls | Purpose and validation |
|---|---|---|
| Login | Username and masked password text boxes, Show Password checkbox, Login button, status label. | Authenticates the user; required fields; Enter activates Login; errors appear in the status label. |
| Dashboard | Summary labels and recent-orders grid. | Displays database-wide record counts, invoice value, payments collected, outstanding balance, and recent activity. |
| Customers | Name, phone, and address text boxes; search box; Add, Update, Delete, Clear buttons; read-only grid. | Maintains customer records; fields are required; phone follows the Egyptian mobile-number rule; delete requires confirmation and respects relationships. |
| Devices | Customer selector; cascading editable ComboBoxes for Device Type, Brand, and Model (visible dropdown arrows); serial text box; search box; CRUD buttons; read-only grid. | Device Type offers Laptop, PC, Mobile, Tablet, Printer, and Other. Brand choices depend on the selected type, and Model choices show only that brand's models for that type (for example Mobile > Samsung shows Galaxy phones, Tablet > Apple shows iPads). Custom types, brands, and models can be typed, are saved, and then appear in the lists. Only existing customers are accepted. Serial must be unique and 4-30 uppercase letters/numbers, optionally separated by internal hyphens (for example `FXP-002` or `DELL5423`). |
| Technicians | Name, phone, specialty text boxes; search; CRUD buttons; read-only grid. | Maintains technician records; required fields and unique phone constraint. |
| Repair Orders | Full-width customer, device, and technician text boxes with suggestions; a status select box; multiline problem and diagnosis boxes; cost and search boxes; CRUD buttons; read-only grid; connected status timeline with completion percentage. | Records and updates repairs; typed relationship values must match existing records, device/customer links remain enforced, and status can be selected from the allowed values and transitions; problem is required and cost must be a non-negative decimal. Cancelled orders are shown with a distinct warning state. |
| Invoices and Payments | Invoice grid; typeable invoice and payment-method combo boxes; amount and notes text boxes; Generate, Preview/Print, Delete Invoice, and Record Payment buttons. | Manages billing; admins can delete only unpaid invoices with no payment records after confirmation; paid or partially paid invoices are protected. Payment must be positive and no greater than the remaining balance. |

### Added or modified controls

| Control or change | Purpose |
|---|---|
| “Process Next” button | With a repair selected, advances it one stage and names that next stage on the button. With no repair selected, processes the oldest waiting repair and assigns the selected technician. Disabled when the selected order is terminal or there is no waiting order. |
| “Previous Viewed” button | Navigates back through selected repair orders. Disabled when history is empty. |
| Search panels | Use a visible label above a styled search input with an example hint on each searchable workspace. |
| Scrollable data-entry forms | Customer, device, technician, and repair-order forms scroll when the available height cannot show every field and action button. |
| Active sidebar navigation | Highlights the workspace opened at startup and keeps the selected item synchronized with the current page. |
| Main toolbar | Provides New Repair, Save, Print, Process Next, and Backup buttons that invoke the same handlers as their corresponding menu commands. Icons are drawn at runtime and carry logical resource IDs. |
| File > Restore Database | Opens a file dialog, validates a backup, requests confirmation, then reloads data. |
| Edit > Cut, Copy, Paste | Applies standard clipboard actions to the last-focused text box. Keyboard shortcuts are Ctrl+X, Ctrl+C, and Ctrl+V. |
| View > Show Repair Lifecycle | Checkable menu option that shows or hides the GDI+ progress timeline, including the current stage, completion percentage, and cancelled state. |
| Repair grid double-click | Opens a read-only repair details dialog with customer, device, diagnosis, lifecycle, and invoice/payment information. |
| Customer grid and Repair Customer text box | Support copying a customer selection into repair intake through drag-and-drop. |
| Device grid and Repair Search text box | Support copying a serial number into repair search through drag-and-drop. |
| Repairs grid data source | Displays the in-memory repair-order list; saved data still comes from SQLite. |

No existing form is replaced; the changes extend the existing FixPoint interface.

### Input and business rules

- Repair cost accepts a non-negative amount from 0 to 100,000 EGP with at most two decimal places; invalid text, negative values, excess precision, and out-of-range values are rejected for both new and updated orders.
- Payment amounts are positive EGP values with at most two decimal places. Invoice balances, paid totals, and delivery eligibility are rounded consistently to piastres.
- Existing databases from earlier application versions may retain required `CustomerId` on invoices or `OrderId` on payments; writes populate these legacy columns when present, while newly created databases keep the normalized schema.
- After an invoice is issued, its amount must continue to match the repair cost.
- An order can become `Delivered` only if an invoice exists, its status is `Paid`, and recorded payments cover the invoice total. The update is guarded in the database statement as well as validated in the interface.
- Payment recording calculates the remaining balance, inserts the payment, and updates invoice status within one SQLite transaction.
- Dashboard separates total invoiced, payments collected, and outstanding balances; invoice and payment calculations consistently use two decimal places.

## Assignment 2 - Task 4: Clipboard and Drag-and-Drop

### Clipboard operations

The Edit menu and keyboard shortcuts operate on text in the last-focused text box.

| Operation | Source | Target | Result | Semantics |
|---|---|---|---|---|
| Cut (Ctrl+X) | Selected field text | Windows clipboard | Removes selected text from the field and places it on the clipboard. | Move text only; no database record moves. |
| Copy (Ctrl+C) | Selected field text | Windows clipboard | Copies text and leaves the field unchanged. | Copy |
| Paste (Ctrl+V) | Clipboard text | Last-focused text box | Inserts text at the caret or replaces selected text. Normal validation applies when saving. | Copy |

### Drag-and-drop interactions

| Drag source | Drop target | Data | Expected result | Semantics |
|---|---|---|---|---|
| Customer row in Customers grid | Customer text box in Repair Orders | Customer ID and display name | Selects the existing customer and loads that customer's devices. | Copy |
| Device row in Devices grid | Repair Orders search box | Device serial number | Searches for matching repair orders. | Copy |

Source rows remain unchanged. No Link operation is implemented. Unsupported drag data is rejected. Clipboard access errors are surfaced to the user.

### Evidence to capture

1. Demonstrate Cut, Copy, and Paste using text fields.
2. Drag a customer to the repair customer field and show its devices load.
3. Drag a device serial to the repair search box and show matching results.
4. Show that both source records remain unchanged.

## Assignment 2 - Task 5: Integration and Demonstration

### Integration summary

The original FixPoint project idea and SQLite schema are retained. The list, queue, and stack are session-level interaction structures; they do not replace persistent storage. File operations, clipboard features, and drag-and-drop use the existing Windows Forms interface.

| Area | Assignment 1 baseline | Integrated extension |
|---|---|---|
| Data handling | SQLite records and repair grid. | In-memory list for display/search, FIFO queue for processing, and stack for prior selections. |
| File handling | Persistent SQLite database and backup menu entry. | SQLite backup API, validated restore, confirmation, and data reload. |
| Controls | Existing login, dashboard, CRUD, repair, and invoice workspaces. | Queue and history buttons; restore file dialog; clipboard Edit menu. |
| Interactions | Mouse/keyboard interactions in existing forms. | Cut/Copy/Paste and Copy-based customer/device drag-and-drop. |
| Graphics | GDI+ repair lifecycle panel and invoice rendering. | Existing graphics remain connected to repair-order state; no decorative-only drawing is added. |
| Menus and toolbar | MenuStrip and keyboard shortcuts. | Checkable lifecycle visibility, command IDs, and icon toolbar routed through shared command handlers. |

### Command specification

The IDs below are unique logical WinForms command names assigned through `ToolStripMenuItem.Name` / `ToolStripButton.Name`; they are not integer Win32 `WM_COMMAND` values.

| Command | Command ID | Purpose and action | Handler | Shortcut / other activation |
|---|---|---|---|---|
| New Repair Intake | `ID_CMD_FILE_NEW` | Opens and clears the repair-order form. | `ExecuteNewOrder` | Ctrl+N; File menu; toolbar |
| Save Active Record | `ID_CMD_FILE_SAVE` | Saves a customer, device, technician, or repair according to the active tab. | `ExecuteSaveActiveRecord` | Ctrl+S; File menu; toolbar |
| Print Invoice | `ID_CMD_FILE_PRINT` | Opens invoice preview/print for the selected invoice. | `ExecutePrintActiveInvoice` | Ctrl+P; File menu; toolbar |
| Backup Database | `ID_CMD_FILE_BACKUP` | Writes a SQLite backup to a selected file. | `BackupDatabaseAsync` | File menu; toolbar |
| Restore Database | `ID_CMD_FILE_RESTORE` | Validates and restores a selected SQLite backup after confirmation. | `RestoreDatabaseAsync` | File menu |
| Exit | `ID_CMD_FILE_EXIT` | Closes the main application window. | `Close` | Alt+F4; File menu |
| Cut | `ID_CMD_EDIT_CUT` | Moves selected text to the clipboard. | `CutActiveText` | Ctrl+X; Edit menu |
| Copy | `ID_CMD_EDIT_COPY` | Copies selected text to the clipboard. | `CopyActiveText` | Ctrl+C; Edit menu |
| Paste | `ID_CMD_EDIT_PASTE` | Inserts clipboard text into the last-focused text box. | `PasteActiveText` | Ctrl+V; Edit menu |
| Show Repair Lifecycle | `ID_CMD_VIEW_LIFECYCLE` | Toggles visibility of the repair lifecycle drawing. | `CheckedChanged` handler | View menu; checked state |
| Open Dashboard | `ID_CMD_VIEW_DASHBOARD` | Displays dashboard workspace. | `SwitchToTab` | Ctrl+1; View menu |
| Open Customers | `ID_CMD_VIEW_CUSTOMERS` | Displays customer workspace. | `SwitchToTab` | Ctrl+2; View menu |
| Open Devices | `ID_CMD_VIEW_DEVICES` | Displays device workspace. | `SwitchToTab` | Ctrl+3; View menu |
| Open Technicians | `ID_CMD_VIEW_TECHNICIANS` | Displays technician workspace. | `SwitchToTab` | Ctrl+4; View menu |
| Open Repair Orders | `ID_CMD_VIEW_REPAIRS` | Displays repair-order workspace. | `SwitchToTab` | Ctrl+5; View menu |
| Open Invoices | `ID_CMD_VIEW_INVOICES` | Displays invoice/payment workspace. | `SwitchToTab` | Ctrl+6; View menu |
| Complete Repair Job | `ID_CMD_OPS_COMPLETE` | Requests completion of the selected eligible repair. | `QuickCompleteRepair` | Ctrl+J; Operations menu |
| Generate Completed Invoices | `ID_CMD_OPS_INVOICE` | Generates missing invoices for completed repairs. | `GenerateInvoicesForCompletedRepairsAsync` | Ctrl+I; Operations menu |
| Record Payment | `ID_CMD_OPS_PAYMENT` | Opens invoice workspace and focuses invoice selection. | Operations menu handler | Operations menu |
| Process Next / Advance Status | `ID_CMD_REPAIR_PROCESS_NEXT` | Advances the selected order one lifecycle status; with no selected order, starts the oldest waiting repair and assigns the selected technician. | `ProcessNextRepairOrder` | Repairs button; toolbar |
| Previous Viewed Order | `ID_CMD_REPAIR_PREVIOUS` | Selects the previous visible order from session history. | `ShowPreviousRepairOrder` | Repairs button |
| Repair Order Details | `ID_CMD_REPAIR_DETAILS` | Displays read-only details for the double-clicked order. | `RepairGridCellDoubleClick` | Double-click a repair row |
| About FixPoint | `ID_CMD_HELP_ABOUT` | Shows application information. | `ShowAboutDialog` | Help menu |

### Resource and implementation mapping

This application is a managed Windows Forms application, not a native `.rc` resource project. Menu/toolbar commands use logical IDs, shortcuts are implemented by `ToolStripMenuItem.ShortcutKeys`, and toolbar bitmaps are drawn at runtime. The dialog boxes are standard Windows Forms `SaveFileDialog`, `OpenFileDialog`, and `PrintPreviewDialog` instances; there is no separate native accelerator table, `.resx` string table, or custom cursor in the current implementation.

| Resource or UI element | Actual ID / implementation name | Purpose |
|---|---|---|
| Main menu | `MainMenuStrip` | File, Edit, View, Operations, and Help commands. |
| Toolbar | `_mainToolbar` | Frequently used commands with matching menu IDs. |
| New repair icon | `NewOrderIconResourceId` (`RES_ICON_NEW_ORDER`) | Green plus bitmap drawn at runtime. |
| Save icon | `SaveIconResourceId` (`RES_ICON_SAVE`) | Blue save bitmap drawn at runtime. |
| Print icon | `PrintIconResourceId` (`RES_ICON_PRINT`) | Printer bitmap drawn at runtime. |
| Process-next icon | `ProcessNextIconResourceId` (`RES_ICON_PROCESS_NEXT`) | Green check bitmap drawn at runtime. |
| Backup icon | `BackupIconResourceId` (`RES_ICON_BACKUP`) | Database bitmap drawn at runtime. |
| Backup dialog | `SaveFileDialog` | Selects the destination `.db` file. |
| Restore dialog | `OpenFileDialog` | Selects a backup `.db` file. |
| Invoice preview | `PrintPreviewDialog` | Previews the invoice before printing. |
| Keyboard shortcuts | `ToolStripMenuItem.ShortcutKeys` | Windows Forms keyboard shortcuts for menu commands. |
| Repair lifecycle panel | `_lifecycleCanvas` | Informational panel; uses the default system cursor and is not a drag target. |
| UI strings | Inline English/Arabic strings in form code | Labels, validation messages, and confirmations; not yet externalized to a localization resource file. |

### Demonstration scenarios

| Scenario | User action and event | Handler | Expected result |
|---|---|---|---|
| Customer and device intake | Enter customer details and click Add Customer; enter device details and click Add Device. | `SaveCustomer`, `SaveDevice` | SQLite stores both records; the grids and customer/device selectors refresh. |
| Repair intake and processing | Create a repair, select a technician, and use Process Next to start the oldest waiting order. Then keep it selected and click the button for each next status. | `SaveRepairOrder`, `ProcessNextRepairOrder` | The selected order advances `Received` → `In Progress` → `Completed` → `Delivered`; the button updates its label to the next valid state. Starting requires a technician, and delivery requires a fully paid invoice. |
| Diagnosis and invoice | Select the order, enter diagnosis/cost, update it to Completed, then generate completed invoices. | `RepairGridSelectionChanged`, `UpdateRepairOrder`, `GenerateInvoicesForCompletedRepairsAsync` | The repair details are saved and an invoice is created. Double-clicking the row opens read-only details. |
| Payment and delivery control | Record a partial payment and try to set Delivered; then pay the remaining balance and try again. | `RecordPayment`, `UpdateRepairOrder`, `RecordPaymentAsync` | Partial payment is recorded transactionally and delivery is blocked with the remaining EGP balance. After full payment, the invoice becomes Paid and delivery is allowed. |
| Backup, restore, and transfer | Create a backup; restore a valid backup after confirmation. Then demonstrate text clipboard commands and customer/device drag-and-drop. | `BackupDatabaseAsync`, `RestoreDatabaseAsync`, clipboard and drag/drop handlers | Valid restore refreshes the UI; cancelled/invalid restore leaves data unchanged; clipboard and drag operations copy data without moving records. |

During the live demonstration, also trigger New Repair, Save, and Print from both their toolbar buttons and their menu/keyboard methods, confirming that each invokes the same application handler.

At least three important commands should be shown through multiple activation methods where supported, with the same operation resulting each time. Existing commands include Save (Ctrl+S), Print (Ctrl+P), and New Repair Intake (Ctrl+N); clipboard commands also have menu and keyboard methods.

### States and expected responses

- Empty waiting queue: Process Next is disabled when no repair is selected; a selected non-terminal repair can still advance.
- Empty navigation history: Previous Viewed is disabled.
- Invalid or stale waiting record: queue refreshes; no false success is shown.
- Invalid restore file: validation rejects it before replacement.
- Cancelled dialog or declined confirmation: database remains unchanged.
- Unsupported drag data: drop is rejected.
- Clipboard failure: warning is shown.
- Successful changes: affected grids and dashboard values are refreshed.

### Usability evaluation and evidence

The assignment request calls for testing with at least five users, recording task completion, difficulties, and feedback, identifying at least three usability issues, and providing revised screens or diagrams. This is a real evaluation activity and must be completed with actual participants; do not present invented participants, timings, feedback, or outcomes as evidence.

Use the following tasks with each participant: (A) register/find a customer and device; (B) create and process a repair; (C) record a partial payment and locate the balance; (D) find an order by serial using drag-and-drop; (E) create or restore a backup. Record success/failure, completion time, assistance required, observed errors, and direct feedback. Obtain any consent required by the instructor and anonymize participant details.

Use a table like this during the evaluation:

| Participant (anonymous ID) | Role/background | Task | Completion/time | Difficulty or feedback |
|---|---|---|---|---|
| U-01 | To be completed | To be completed | To be completed | To be completed |
| U-02 | To be completed | To be completed | To be completed | To be completed |
| U-03 | To be completed | To be completed | To be completed | To be completed |
| U-04 | To be completed | To be completed | To be completed | To be completed |
| U-05 | To be completed | To be completed | To be completed | To be completed |

The following are candidate usability risks to test, not claimed participant findings:

1. New users may not notice that Process Next requires a technician selection.
2. Users may not understand why delivery is blocked while an invoice balance remains.
3. Users may confuse drag-and-drop copy behavior with moving/removing a customer or device.

After the real evaluation, retain at least three issues supported by observed evidence and document severity, proposed change, revised interface, and retest result. Replace or reject these hypotheses if the evidence does not support them.

Capture genuine screenshots of the menu bar, Repairs tab, backup/restore dialogs, and interactions. Static screenshots alone do not prove working behavior; accompany them with interaction flows or a live demonstration.

### Course-topic integration

1. **Events and event handling:** Button, menu, keyboard, selection, text-change, and drag/drop events invoke handlers that validate input and update the interface or database.
2. **Graphics and drawing:** The existing GDI+ repair lifecycle indicator communicates the selected repair's current stage.
3. **Keyboard, mouse, and input:** Existing shortcuts and form navigation are complemented by clipboard shortcuts and drag-and-drop.
4. **Menus and resources:** File and Edit menus expose the new commands. These additions use standard WinForms dialogs and controls; they do not add native Win32 icon/cursor/resource-table assets.
5. **Forms:** The changes extend existing FixPoint workspaces without changing the project's original purpose.

## Assessment criteria and submission status

### Pass criteria

| Criterion | Implemented evidence |
|---|---|
| P9 | `List<RepairOrderSummary>`, `Queue<int>`, and `Stack<int>` support repair data operations and are demonstrated in the Repairs workspace. |
| P10 | SQLite persistence plus validated backup/restore implement open, read, write, save, close, cancellation, integrity, and restore error handling. |
| P11 | Existing FixPoint forms retain their role and CRUD purpose; the process, history, lifecycle, restore, and clipboard controls are reviewed and integrated. |
| P12 | Text Cut/Copy/Paste and Copy-based customer/device drag-and-drop are implemented with source, target, transferred data, and effect documented. |
| P13 | All Assignment 2 features are integrated into the existing computer-repair application without replacing its Assignment 1 purpose or schema. |

### Merit criteria

| Criterion | Justification |
|---|---|
| M2 | SQLite is suitable for normalized relational repair data; `List` supports display/search, `Queue` models FIFO repair intake, and `Stack` supports backward navigation. |
| M3 | Controls use the existing workflow and avoid duplicate or incompatible forms; menus, toolbar icons, dialogs, and shortcuts share logical command handlers. |
| M4 | Clipboard is appropriate for text fields and Copy drag-and-drop preserves source records; move/link behavior is rejected or not used where it would alter persistent data unintentionally. |

### Distinction criterion

| Criterion | Evidence and remaining evaluation |
|---|---|
| D2 | The implementation demonstrates integrated repair, persistence, controls, clipboard, drag-and-drop, graphics, menus, and invoice/payment behavior. Real usability evidence, screenshots, and a live demonstration must be collected and compared with the original requirements. |

The application changes documented here have been implemented in the project. The latest build completed with 0 warnings and 0 errors. The five-user evaluation, genuine screenshots, live demonstration evidence, event-flow diagrams, and functional/control specification tables remain academic evidence to prepare from the running application.

## Final interface and workflow improvements

- Original interface design retained (dark sidebar, dashboard cards, styled grids and inputs), with layout fixes so dashboard values and repair action buttons are fully visible.
- Dashboard metric cards and the Repair Orders action bar are sized so values and all six action buttons remain fully visible.
- Repair-order validation resolves the selected customer, device, and technician reliably and names the specific missing field in Arabic when input is genuinely incomplete.
- Cascading Device Type / Brand / Model dropdowns with a built-in catalog for Laptop, PC, Mobile, Tablet, and Printer, merged with values already stored in the database.
- Automatic Pending invoice on Completed (duplicate-safe), documented above.

## Current feature list

- Login with admin, employee, and technician roles.
- Dashboard with live statistics.
- Customer, device (cascading type/brand/model dropdowns), and technician management.
- Automatic Pending invoice when a repair is completed.
- Repair-order lifecycle, search, list display, FIFO processing, and previous-selection navigation.
- SQLite persistence with database backup and validated restore.
- Edit-menu Cut/Copy/Paste for text fields.
- Copy-based drag-and-drop from customer/device grids to repair-order controls.
- Invoice generation, preview, and printing. When a repair reaches **Completed**, a Pending invoice is created automatically (no duplicates); completed/delivered orders missing an invoice are backfilled on startup and when Invoices opens. The Generate Completed Invoices command remains as a manual fallback.
- Payment recording with remaining-balance validation.
