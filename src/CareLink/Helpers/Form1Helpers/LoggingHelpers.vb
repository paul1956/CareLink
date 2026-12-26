' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Reflection
Imports System.Runtime.CompilerServices
Imports System.Threading

Public Module LoggerManager

    Private Const FallbackLogPattern As String = "CareLink_Log_*.log"

    Private ReadOnly s_fallbackStateLock As New Object()

    Private s_fallbackFailure As String

    Private s_fallbackVersion As Long

    Private s_fallbackLogWriter As Action(Of String, LogLevel) = AddressOf WriteDefaultFallbackLog

    Private s_loggerForm As LoggerForm

    Private s_loggerReady As AutoResetEvent

    Private s_loggerThread As Thread

    ' Controls whether verbose logging is enabled. Verbose messages are only
    ' emitted when this flag is true.
    Private s_verboseLogging As Boolean = False

    ' Fallback log folder for first-run users when the logger window is not visible.
    Friend s_fallbackLogFolder As String =
        Path.Combine(Environment.GetFolderPath(folder:=Environment.SpecialFolder.LocalApplicationData),
                     "CareLink",
                     "Logs")

    ' Controls whether the on-screen logger is shown/used. Initialized in InitLogger.
    ' The authoritative storage for this flag lives in ProgramVariables.SystemVariables
    ' to avoid duplicate module-level symbols that cause ambiguous references.
    ' Do NOT base this on Debugger.IsAttached — the app is frequently run under
    ' a debugger during development and that should not change runtime logging.
    Public Enum LogLevel
        ErrorLevel
        WarningLevel
        InfoLevel
        VerboseLevel
    End Enum

    Friend ReadOnly Property FallbackLogFailure As String
        Get
            SyncLock s_fallbackStateLock
                Return s_fallbackFailure
            End SyncLock
        End Get
    End Property

    Friend ReadOnly Property FallbackLogVersion As Long
        Get
            Return Interlocked.Read(location:=s_fallbackVersion)
        End Get
    End Property

    Friend Sub CleanupFallbackLogs(logFolder As String, referenceDate As Date)
        Dim failures As New List(Of Exception)()
        For Each filePath As String In GetFallbackLogFiles(logFolder)
            Try
                If IsFileOlderThan(path:=filePath, days:=30, referenceDate) Then
                    File.Delete(path:=filePath)
                End If
            Catch ex As FileNotFoundException
                ' A file removed by another process no longer needs cleanup.
            Catch ex As DirectoryNotFoundException
                ' A directory removed by another process no longer needs cleanup.
            Catch ex As Exception When TypeOf ex Is IOException OrElse
                                       TypeOf ex Is UnauthorizedAccessException OrElse
                                       TypeOf ex Is Security.SecurityException
                failures.Add(item:=ex)
            End Try
        Next
        If failures.Count > 0 Then
            Throw New AggregateException(message:="Could not remove one or more old fallback logs.", failures)
        End If
    End Sub

    Friend Function GetFallbackLogFiles(logFolder As String) As String()
        Try
            Return Directory.GetFiles(path:=logFolder, searchPattern:=FallbackLogPattern)
        Catch ex As DirectoryNotFoundException
            If File.Exists(path:=logFolder) Then
                Dim message As String =
                    $"The fallback log path is not a directory: {logFolder}"
                Throw New IOException(message, innerException:=ex)
            End If
            Return Array.Empty(Of String)()
        End Try
    End Function

    Friend Sub RecordFallbackLogFailure(operation As String, ex As Exception)
        Dim failure As String = $"{operation}: {ex.Message}"
        SyncLock s_fallbackStateLock
            s_fallbackFailure = failure
        End SyncLock
        Interlocked.Increment(location:=s_fallbackVersion)
        Trace.TraceError(message:=failure)
    End Sub

    Friend Sub ConfigureFallbackLogDestination(logFolder As String, writer As Action(Of String, LogLevel))
        If String.IsNullOrWhiteSpace(value:=logFolder) Then
            Throw New ArgumentException(message:="A log directory is required.", paramName:=NameOf(logFolder))
        End If
        ArgumentNullException.ThrowIfNull(argument:=writer)
        s_fallbackLogFolder = logFolder
        s_fallbackLogWriter = writer
    End Sub

    Private Sub WriteDefaultFallbackLog(message As String, level As LogLevel)
        WriteFallbackLog(message, level, logFolder:=s_fallbackLogFolder)
    End Sub

    Friend Sub WriteFallbackLog(message As String, level As LogLevel, logFolder As String)
        If level <> LogLevel.ErrorLevel AndAlso level <> LogLevel.WarningLevel Then
            Return
        End If

        Try
            Directory.CreateDirectory(path:=logFolder)

            Dim timestamp As String =
                Date.UtcNow.ToString(format:="yyyyMMdd_HHmmss_fff",
                                     provider:=CultureInfo.InvariantCulture)
            Dim fileName As String =
                Path.Combine(logFolder, $"CareLink_Log_{timestamp}_{Guid.NewGuid():N}.log")

            Dim entry As Assembly =
                If(Assembly.GetEntryAssembly(), Assembly.GetExecutingAssembly())

            Dim asmVersion As String =
                If(entry.GetName().Version?.ToString(), "?")

            Dim lines As New List(Of String) From {
                $"TimestampUTC: {Date.UtcNow.ToString(format:="o",
                                                      provider:=CultureInfo.InvariantCulture)}",
                $"AppVersion: {asmVersion}",
                $"OS: {Environment.OSVersion}",
                $"Machine: {Environment.MachineName}",
                $"Culture: {CultureInfo.CurrentCulture.Name}",
                $"UICulture: {CultureInfo.CurrentUICulture.Name}",
                $"ThreadId: {Environment.CurrentManagedThreadId}",
                "--- Message ---",
                message
            }

            File.WriteAllLines(path:=fileName, contents:=lines)
            Interlocked.Increment(location:=s_fallbackVersion)
        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is Security.SecurityException OrElse
                                   TypeOf ex Is ArgumentException OrElse
                                   TypeOf ex Is NotSupportedException
            RecordFallbackLogFailure(operation:="Could not write fallback log",
                                     ex)
        End Try
    End Sub

    ''' <summary>
    '''  Initializes the logger form. If the logger form is not already created
    '''  or has been disposed, it creates a new instance of LoggerForm.
    '''  If a debugger is attached, it shows the logger form.
    ''' </summary>
    Public Sub InitLogger(show As Boolean)
        If s_loggerForm Is Nothing OrElse s_loggerForm.IsDisposed Then
            ' Start the logger on a dedicated STA UI thread so it remains
            ' responsive while modal dialogs run on the main UI thread.
            s_loggerReady = New AutoResetEvent(initialState:=False)
            s_loggerThread = New Thread(
                start:=Sub()
                           Dim form As New LoggerForm()
                           s_loggerForm = form
                           Try
                               ' Ensure the form's window handle is created on this (logger) thread
                               Dim handle As IntPtr = form.Handle

                               s_loggerReady.Set()

                               ' Do not pass the form to Application.Run — creating the form here
                               ' but running Application.Run() without a main form prevents the
                               ' form from being shown automatically. We will show it later
                               ' on demand via Invoke/BeginInvoke when SystemVariables.s_showLogger
                               ' is set to True. Ensure the thread exits when the form is closed.
                               AddHandler form.FormClosed, Sub() Application.ExitThread()
                               Application.Run()
                           Finally
                               ' Ensure the event is set if Run exits unexpectedly
                               s_loggerReady.Set()
                           End Try
                       End Sub)
            s_loggerThread.SetApartmentState(state:=ApartmentState.STA)
            s_loggerThread.IsBackground = True
            s_loggerThread.Start()

            ' Wait for the logger form to be created on its thread
            Try
                s_loggerReady.WaitOne()
            Catch
            End Try

            ' Keep the menu checkbox in sync when possible.
            Try
                Form1.MenuViewShowLogger.Checked = show
            Catch
                ' Ignore failures accessing the main form
            End Try
        End If
        ' Only enable the on-screen logger when explicitly requested by the caller.
        s_showLogger = show
        If s_showLogger Then
            ' Show it on its own thread so it remains
            ' clickable/movable while modal dialogs are displayed on the main UI thread.
            Try
                If s_loggerForm IsNot Nothing Then
                    Dim act As New Action(
                        start:=Sub()
                                   Try
                                       If Not s_loggerForm.Visible Then
                                           s_loggerForm.Show()
                                       End If
                                   Catch
                                   End Try
                               End Sub)
                    If s_loggerForm.InvokeRequired Then
                        s_loggerForm.BeginInvoke(act)
                    Else
                        act()
                    End If
                End If
            Catch
            End Try
        End If
    End Sub

    ''' <summary>
    '''  Logs a message to the logger form, or writes warnings and errors to a fallback file when it is hidden.
    ''' </summary>
    ''' <param name="message">The message to log.</param>
    ''' <param name="verbose">Whether the message requires verbose logging to be enabled.</param>
    ''' <param name="level">The severity of the message.</param>
    <Extension>
    Public Sub LogMessage(message As String,
                          Optional verbose As Boolean = False,
                          Optional level As LogLevel = LogLevel.InfoLevel)

        Try
            ' If this is a verbose message and verbose logging is disabled, skip it.
            If verbose AndAlso Not s_verboseLogging Then
                Return
            End If

            ' Compose an output string that includes the log level for clarity.
            Dim output As String =
                If(level = LogLevel.InfoLevel,
                   message,
                   $"[{level}] {message}")

            ' Always write to Debug output so developers can see messages when attached
            'Debug.WriteLine(output)

            If s_showLogger Then
                If s_loggerForm IsNot Nothing AndAlso Not s_loggerForm.IsDisposed Then
                    s_loggerForm.LogMessage(message:=output)
                End If
            Else
                s_fallbackLogWriter(output, level)
            End If
        Catch ex As Exception
            RecordFallbackLogFailure(operation:="Could not log message",
                                     ex)
        End Try
    End Sub

    ''' <summary>
    ''' Enable or disable verbose logging at runtime. Verbose messages passed to
    ''' LogMessage(message, verbose:=True) will only be logged when enabled.
    ''' </summary>
    Public Sub SetVerboseLogging(enabled As Boolean)
        s_verboseLogging = enabled
    End Sub

    ''' <summary>
    '''  Updates a log message in the logger form based on the provided start and
    '''  end keys. If the end key is an empty string, it replaces the entire line
    '''  starting from the start key.
    ''' </summary>
    ''' <param name="message">
    '''  The new message to replace the existing one.
    ''' </param>
    ''' <param name="startKey">
    '''  The key identifying the start of the message to update.
    ''' </param>
    ''' <param name="endKey">
    '''  The key identifying the end of the message to update.
    '''  </param>
    Public Sub UpdateMessage(message As String,
                             Optional startKey As String = "",
                             Optional endKey As String = "")
        If s_showLogger Then
            If s_loggerForm IsNot Nothing AndAlso Not s_loggerForm.IsDisposed Then
                s_loggerForm.UpdateLogMessage(startKey, endKey, message)
            End If
        End If
    End Sub

End Module
