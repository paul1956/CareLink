# CareLink™ For Windows

## Download Latest Release from
https://GitHub.com/paul1956/CareLink/releases/

# Description

This application is designed to show all the available pump data in a
  visual version that mimics the one on iPhone and in tables that can
  be exported to Microsoft Excel or the Clipboard.

![Same display](https://GitHub.com/paul1956/CareLink/blob/master/Screenshot%202022-10-08%20203350.png?raw=true)

Some data is filtered out by default because I could not see any use
  for it. You can turn off filters from Options Menu. but performance
   will suffer.

# Disclaimer And Warning
This project is intended for educational and informational purposes
  only.
It relies on a series of fragile components and assumptions, any of
  which may break at any time.
It is not FDA approved and should not be used to make medical decisions.
It is neither affiliated with nor endorsed by Medtronic, and may
  violate their Terms of Service.
Use of this code is without warranty or formal support of any kind.
Try it out and send feedback.

# Required Settings

A directory MyDocuments/CareLink/Settings contains a Settings File
  which is initially blank it will contain information about your pump
  that is not available from CareLink™.

- Pump AIT
- Insulin Type from drop down List, currently limited to 5 popular pump
   insulin type open issue it yours is missing and one listed isn't
   close
- A check box to allow selection of AIT decay algorithm (one uses pump
   value for 770G only and an advanced one that is based on Insulin
   Type).
- For MiniMed™ 780G it allows setting you pump Target SG for MiniMed™
   770G its fixed at 120
- There is an area where you can enter your Carb Ratio by time.

## WebView2

CareLink uses the latest stable `Microsoft.Web.WebView2` NuGet package for its WebView2 APIs. The package does not include the browser runtime; the Evergreen WebView2 Runtime must be installed on the system. If it is missing, CareLink offers to open [Microsoft's WebView2 download page](https://developer.microsoft.com/microsoft-edge/webview2/#download-section), where you can install the Evergreen Runtime, then restart CareLink. No Evergreen bootstrapper is bundled with the application.

## Refreshing the Device Settings report

After a successful patient login, CareLink offers to open the selected regional CareLink Personal
site in Microsoft Edge. Sign in, open Reports, select only Device Settings, and click Generate Reports
to download the PDF. Return to CareLink, select the downloaded PDF, and confirm the patient before
replacing the saved report. You can skip the refresh; cancellation, an invalid report, or a failed
import leaves the existing PDF unchanged. Care Partner logins do not run this workflow.

To refresh on demand, use **Start Here > Refresh Device Settings Report** while logged in as a
patient. The refreshed report is available in Pump Setup; the action does not automatically change
existing pump configuration settings. Manual PDF import remains available.

## Patient time zone

CareLink uses the patient's server time-zone name unless **Options > Use Local TimeZone** is enabled.
If the name is unknown or ambiguous, choose the patient's location from the Windows time-zone list;
selecting **Use local for now** uses the computer's time zone for this session. A saved selection
applies to every patient reporting the same server name and can be changed with **Options > Select
Patient Time Zone**. Mappings are stored in `%LOCALAPPDATA%\CareLink\TimeZoneMappings.json`.
Windows zone IDs often say `Standard Time` but include daylight-saving rules as well; the timestamp's
own date determines the applicable offset, including for saved files. Displayed times can be incorrect
if the wrong location or local fallback is chosen.

## Fallback logs

When the logger window is hidden, warnings and errors are saved in `%LOCALAPPDATA%\CareLink\Logs`.
A red alert in the bottom status bar indicates that fallback logs exist or that logging failed; hover
for details or click it to open cleanup. **Start Here > Cleanup Obsolete Files** also lists the logs
alongside error reports. Selected files are sent to the Recycle Bin. At startup, fallback logs more
than 30 days old are automatically deleted; newer logs and other files are left untouched.

## Notification messages

CareLink first checks its curated legacy and Flex fault-ID templates. If no template matches, it uses
an explicit notification resource key when available, or infers one from the fault ID only when the
match is unambiguous in the embedded `Text.json` bundle or its downloaded cache. Legacy IDs have no
decimal point; Flex IDs do, and trailing fractional zeros do not change their value.

Curated messages can contain placeholders such as `(triggeredDateTime)` and `(unitsRemaining)`.
Placeholder names start with a lowercase letter and contain only letters and digits, without spaces.
Supported names are `activeInsulinResetTime`, `alertClearType`, `basalName`, `bgValue`,
`criticalLow`, `deliveredAmount`, `lastSetChange`, `lowLimit`, `notDeliveredAmount`,
`programmedAmount`, `reminderName`, `resolved`, `secondaryTime`, `secondaryTimeReminder`,
`sensorUpdateTime`, `sg`, `sg64`, `suspendedSince`, `triggeredDateTime`, `units`,
`unitsRemaining`, and `vbCrLf`. Values are substituted when available; otherwise the placeholder
remains visible.

Bundle messages can also contain indexed placeholders such as `{0}` and `{1}`. Add per-key mappings
in `GetBundlePlaceholderValues` using the notification's additional information; placeholders without
mapped values remain visible. Only a few per-key values are populated yet.

## PDF parser tests

The reviewed, anonymized legacy and Flex PDF fixtures are in `src\TestProject\TestData`.
The value tests depend on the exact contents of the fixtures. A required-fixture test fails if
any of the 12 checked-in reports is missing, even if individual fixture tests are skipped.
Present but invalid files also fail. The anonymized header values are used to verify parsing;
never add real personal information to test assertions. Test-run fallback messages are held in memory
instead of being written to the application's log directory.

Only the listed, reviewed fixtures are exempt from the Git ignore rule for PDFs. Keep other
reports private, and never replace a tracked fixture with a confidential report. Synthetic parser
and extraction tests supplement the fixture tests but do not alone establish reader parity.

The application reads Legacy and Flex settings with PdfPig. The reviewed fixtures have permanent
FreeSpire-derived JSON baselines in `src\TestProject\TestData\PdfBaselines`; tests compare complete
serialized records, including user name, device information, and basal patterns, allowing leading
and trailing whitespace differences in strings. Legacy table cells are also compared against saved
FreeSpire-derived references in `src\TestProject\TestData\PdfTableBaselines`. Neither the application
nor the tests require FreeSpire. Never replace these baselines with real personal data.

Legacy tables are reconstructed from clipping geometry; unsupported layouts are rejected. Flex
settings use visual text lines and require the expected report sections. Unreadable PDFs, unrelated
reports, and reports missing required sections are rejected and reported rather than used as pump
settings. The fixture baselines cover the reviewed reports, not arbitrary future layouts; changes to
the Flex generator may require updated extraction and additional reviewed fixtures.

Legacy reports retain all eight fixed basal names; Flex reports retain the names present in the report.
Both formats require at least one active basal pattern with valid rates for the report to be valid.

## Updated
1/1/2027

## What's New
New in 6.3.1.0
- Rewrite PDF parsing to improve accuracy, especially for reports with new layouts.

New in 6.3.0.1
- Fix issue with mmol/L to mg/dL conversion handling that caused incorrect rounding for some values.

New in 6.3.0.0
- Fix refresh issues with charts and other data when using the new CareLink™ API.
- Complete rewrite of mmol/L to mg/dL conversion handling to improve accuracy and performance.
- Updated Plotting and Charting to improve performance and response time.
- Complete replacement of Timezone handling to improve accuracy.

New in 6.2.1.3
- Improve logging of errors and exceptions to help diagnose issues with the application.
- Added additional error handling to prevent crashes and improve stability of the application.
- Add support to remove old and stale logs.
- Use resourceBundle strings when FaultId is not available

New in 6.2.1.2
- Update Vb skills and instructions
- Improve Test Coverage and make it harder to push private PDF Files to GitHub
- General code cleanup and refactoring
- Implemented Hash to detect changes in PatientData and avoid unnecessary processing of unchanged data.

New in 6.2.1.1
- Fix IsFlex (now IsFlexFit) which was always returning false for FlexFit pumps. 
- This caused the FlexFit pump to be treated as a Legacy pump and prevented the Flex PDF
report from being parsed correctly.

New in 6.2.1.0
- Fix crash when Sensor Messages are missing
- Support more Settings PDF layouts and improve parsing of some existing layouts.
- Update application image

New in 6.2.0.1
- Improve user prompt for new error messages to include time
  of occurrence and other relevant details.
- Make the error message prompt more user-friendly and informative, helping users provide accurate information
  for unknown fault IDs.

New in 6.2.0.0
- Replace FreeSpire PDF library with PdfPig for parsing and extracting text from CareLink™ PDF reports.
-   This change improves performance, reduces dependencies, and enhances compatibility with various PDF formats.

New in 6.1.7.0
- When CareLink encounters an unknown numeric fault ID, it asks for a message and saves it

New in 6.1.6.1
- Cleanup only

New in 6.1.6.0
- Add support for LightMode and DarkMode in .Net 11.0
- Remove legacy DarkMode support for .Net 10.0 and earlier

New in 6.1.5.0
- Improve DataGridView formatting for better readability

New in 6.1.2.0
- Improve handling of Active Insulin percision
- Improve time till next update
- Fix transient issue with login where retry always said.
- Add addiotional tests 


New in 6.1.1.0
- fix: reject token files older than seven days
Check token-file last-write time before reading and return Nothing for
stale files. Add a regression test for an eight-day-old token file.

- Always use Latest NuGet Package for WebView2
- Fix SensorTimeLeftLabel to improve readability

New in 6.1.0.0
- Improve Cursor handling in DataGridView controls
- Update background color of SplitCountainer controls to match Dark Mode

New in 6.0.5.0
- Add support for new CareLink™ API changes in EU.
- Add improved logging

New in 6.0.3.1
- Finally fix refresh issue

New in 6.0.2.5
- Add Flag Support to login
- Fix Active Insulin Estimate for FLex

New in 6.0.2.0
- Resctucture code to support new CareLink™ API changes.
- Support Flex PDF report and other new Flex features.
- Use WebView2 for CareLink login.

New in 6.0.1.8
- Update OAuthBrowserForm to display server URL.
- Fix issue with login when using non-US/Europe server.

New in 6.0.1.7
- Fix DataGridView formatting.

New in 6.0.1.6
- Add additional logging to help debug login issues

New in 6.0.1.3
- Fix non US/Europe Login

New in 6.0.1.2
- Restructure Image handling to make it reusable
- Add support for production logging

New in 6.0.1.1
- Cleanup Formatting
- Login improvements
- Improve handling of new CareLink™ API changes
- Improve Flex support

New in 6.0.1.0
Minor improvements in Json handling

New in 6.0.0.3
- Add AdjustFontToFitWidth
- Add Description support for Enums
- Cleanup CursorSetPictureBox handling
- Fix Formatting in multiple files
- Fix Shield control formatting
- Redo all CountryCode Handling to handle other Regions in DropDowns
- Restore full Region list

New in 6.0.0.2
- Support for Flex including improved graphics
- FireFox was replaced with WebView2
- Support for Clinical Logins
- .Net 11 graphics

New in 6.0.0.1
- Cached Fonts to improve performance.
- Fix issue with new login process that broke login for some users.
- Fixed formating of Time variables where the colon was surrounded by a space.
- Added new message to support new CareLink™ API.

New in 6.0.0.0
- Support for new new MiniMed Flex pump and new CareLink™ API including Clinical participants.
- Work needed to support new Flex PDF settings report and other new Flex features.

New in 5.2.3.4
- Fix GetCarbRatio to handle boundries better

New in 5.2.3.3
- Add misssing License headers for tests.
- Replace Now with Date.Now
- Add Tests
- Improve login and recovery code

New in 5.2.3.2
- Update support for new Sensor Ending alerts

New in 5.2.3.1
- Fix memory leak in login process and improve error handling for login issues.
- Fix color of StartWidget when using Dark Mode in .Net 10.0.
- Remove unused code related to new login flow in HttpClientExtensions.


New in 5.2.3.0
- Remove .Net 9.0 workarounds and make .Net 10.0 the minimum target framework.
- Fix some issues with the new login process and improve error handling.

New in 5.2.2.1
- Add SafeDeleteFile to handle deleting files that are in use by another process, such as the login file that may be left behind if the login process is interrupted. This will help prevent issues with stale login files and improve the overall user experience.
- Add new sensor message DURATION_CHANGED_TO_SHORT

New in 5.2.2.0
- Make .Net 10.0 the default target framework.

New in 5.2.1.1
- Force FireFox to close after login to prevent
  multiple instances running.

New in 5.2.1.0
- Fixes new login process that broke login.
- Temporary fix until I can figure out how to handle the new
  login process.

New in 5.2.0.0
- Introduced new data visualization for Pump Setting for better user
  experience. These new visualizations provide a more intuitive and
  user-friendly interface for viewing pump settings and is also
  available as a standalone application PumpSetup.exe.
- Enhanced performance for data loading and processing.
- Major refactoring of the codebase to improve maintainability and
  readability.

New in 5.0.4.0
- Improve navigation and usability of the application.
- Improve the display of time units like "hours" and "minutes" in the
   UI.

New in 5.0.3.9
- Add support for Time in Tight Range (TiTR) thresholds in Settings
   file.
- Display Carb Ratio in SummaryPage when mouse hovers over the
   Carb Ratio label.

New in 5.0.3.8
- Fix issue with Speech to Text.

New in 5.0.3.7
- Improved accuracy of TiTR results through session-specific
   adjustments the adjustments are made based on the specific
   session data.

New in 5.0.3.6
- Enhance performance for Time in Range and TITR calculations.
- Add support of Time In Tight Range (TITR) calculation.

New in 5.0.3.6
 - Enhance performance for Time in Range and TITR calculations.
 - Add support of Time In Tight Range (TITR) calculation

New in 5.0.3.5
 - Use NET9_0 test instead of Not Full FullDarkModeSupport to
   support Dark Mode in .NET 9.0
 - Improve Summary Page formatting
 - Fix crash when No Data From Pump
 - Show UI when using TestData

New in 5.0.3.4
 - Make Basal Per Hour table easier to read.

New in 5.0.3.3
 - Reorganize "Last 24 Hour Totals".
 - Improve responsiveness of the application while loading data.

New in 5.0.3.2
 - Fix handling of DataGridView Controls, where once a control
   had a row it would not display the empty message.

New in 5.0.3.1
 - Update table names and other logic so that
     "Return to Summary Page" works correctly
 - Fix display of user notifications after data loading.

New in 5.0.3.0
 - Fix IsMinBasal algorithm
 - Cleanup formatting for all the tables, including update
     function names to better reflect what they do
 - Enhanced feature for better user experience in DataGrid view.

New in 5.0.2.6
 - All Table columns are not sortable except the RecordNumber
    column on Sensor Glucose Table

New in 5.0.2.5
 - Code cleanup and refactoring
 - Rename decimalDigits to digits in arguments
 - Rename listOfClass to classCollection
 - After cancelled login attempt and then successfully logging
     in make TabControlPages Visible

New in 5.0.2.4
 - Improved user interface for settings management.
 - Enhanced data visualization options for better user experience.

New in 5.0.2.3
 - Fixed creation of CareLinkErrorReportFile and loading of
     it caused by incorrect removal of personal information.

New in 5.0.2.2
 - Optimized data loading speed for improved performance.

New in 5.0.2.1
 - Added support if .Net 9.0 with DarkMode Tabs and StatusStrip.
 - Fixed error where login was failing because
     Python Login Client could not be found

New in 5.0.2.0
 - Cleanup and address many formatting issues where titles were cut off
 - Improved handling of edge cases in title formats.

New in 5.0.1.5
 - Offer to delete stale login file
 - Update text in notificationMessages for 801
 - Update s_sensorUpdateTimes to correct times
 - Fix login error messages and support deleting LoginDataFile on errors

New in 5.0.1.4
 - Fixed sizing of TableLayoutPanelNotificationsCleared

New in 5.0.1.2
 - Exclude Login Code that is not currently used
 - Pass Form1 as a Function parameter wherever possible,
     when not possible use My.Forms.Form1
 - Update NuGet packages

New in 5.0.1.1
 - Many fixes in formatting
    - Add some Usings
    - Autosize Rows in DgvSGs
    - Improve Wrap support of last column
    - Remove old code from ColumnAdded handlers
    - Revamp DarkMode handling
    - Improve empty DGV display
    - Improve Meal Record matching
    - Add support for message 113
    - Reorganize and improve Insulin display
    - Fix lowLimit variable names
    - Fix GetCarbRatio

New in 5.0.1.0
 - Suspend Layout while creating Notification Tables

New in 5.0.0.11
 - Hide patient name and other personal information in Snapshots
 - Use PatientDataElement for all stored files and make it Global
 - Move CleanPatientData to new helper file
 - Rename MenuStartHereSnapshotSave to MenuStartHereSaveSnapshotFile
 - Fix missing hardwareRevision string


New in 5.0.0.10
 - Improve formatting of summary data
 - Fix and simplify Summary formatting
 - Fix DGV copy without header text.

New in 5.0.0.9
 - Fix for crash in tab navigation

New in 5.0.0.8
 - Fix Status Bar text color' this is a temporary fix until
     I can find a better way to handle
   Dark Mode with controls that don't support it like StatusStrip 

New in 5.0.0.7
 - Parse Json data using CurrentCulture
 - Fix processing of export data
 - Add new fault codes
 - Fix TIR Calculation

New in 5.0.0.5
 - Fixes handling of Manual Mode Suspend

New in 5.0.0.3
 - Fixes plotting of TIR and other values

New in 5.0.0.2
 - Supports new V11 Medtronic API

New in 4.0.2.0
  - Limited dark mode support

# Requires for running
- .NET Core 9.0 or later
- Windows 10 or later

# Requires for development
- Visual Studio 2022 Version 17.14.0 Preview 2.0
- .NET Core 9.0.0 or later
- Windows 10 or later

# License
- MIT

# Technologies
  - Windows Forms
  - dotnet-core

# Topics
- Medtronic CareLink™ data display

## Known Issue for developers only

For the visualization layer I use the open source
  System.Windows.Forms.DataVisualization library
https://GitHub.com/Kirsan31/WinForms-DataVisualization