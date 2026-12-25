' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class FallbackLoggingTests

    <Fact>
    Public Sub CleanupFallbackLogs_DeletesOnlyMatchingFilesStrictlyOlderThanThirtyDays()
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), $"CareLink-logs-{Guid.NewGuid():N}")
        Directory.CreateDirectory(path:=directoryPath)
        Dim oldLog As String = Path.Combine(directoryPath, "CareLink_Log_old.log")
        Dim boundaryLog As String = Path.Combine(directoryPath, "CareLink_Log_boundary.log")
        Dim recentLog As String = Path.Combine(directoryPath, "CareLink_Log_recent.log")
        Dim unrelated As String = Path.Combine(directoryPath, "other.log")
        Try
            For Each filePath As String In {oldLog, boundaryLog, recentLog, unrelated}
                File.WriteAllText(path:=filePath, contents:="test")
            Next
            Dim referenceDate As New Date(year:=2025,
                                          month:=2,
                                          day:=14,
                                          hour:=12,
                                          minute:=0,
                                          second:=0,
                                          kind:=DateTimeKind.Utc)
            File.SetLastWriteTimeUtc(path:=oldLog, lastWriteTimeUtc:=referenceDate.AddDays(value:=-31))
            File.SetLastWriteTimeUtc(path:=boundaryLog, lastWriteTimeUtc:=referenceDate.AddDays(value:=-30))
            File.SetLastWriteTimeUtc(path:=recentLog, lastWriteTimeUtc:=referenceDate.AddDays(value:=-1))
            File.SetLastWriteTimeUtc(path:=unrelated, lastWriteTimeUtc:=referenceDate.AddDays(value:=-31))

            CleanupFallbackLogs(logFolder:=directoryPath, referenceDate)

            File.Exists(path:=oldLog).Should().BeFalse()
            File.Exists(path:=boundaryLog).Should().BeTrue()
            File.Exists(path:=recentLog).Should().BeTrue()
            File.Exists(path:=unrelated).Should().BeTrue()
        Finally
            For Each filePath As String In Directory.GetFiles(path:=directoryPath)
                File.Delete(path:=filePath)
            Next
            Directory.Delete(path:=directoryPath)
        End Try
    End Sub

    <Fact>
    Public Sub CleanupFallbackLogs_ReportsLockedFiles_AndContinuesCleaning()
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), $"CareLink-logs-{Guid.NewGuid():N}")
        Directory.CreateDirectory(path:=directoryPath)
        Dim lockedLog As String = Path.Combine(directoryPath, "CareLink_Log_locked.log")
        Dim removableLog As String = Path.Combine(directoryPath, "CareLink_Log_removable.log")
        Try
            File.WriteAllText(path:=lockedLog, contents:="test")
            File.WriteAllText(path:=removableLog, contents:="test")
            Dim referenceDate As Date = Date.UtcNow
            File.SetLastWriteTimeUtc(path:=lockedLog,
                                     lastWriteTimeUtc:=referenceDate.AddDays(value:=-31))
            File.SetLastWriteTimeUtc(path:=removableLog,
                                     lastWriteTimeUtc:=referenceDate.AddDays(value:=-31))

            Using lockedFile As New FileStream(path:=lockedLog,
                                               mode:=FileMode.Open,
                                               access:=FileAccess.Read,
                                               share:=FileShare.None)
                Dim act As Action =
                    Sub()
                        CleanupFallbackLogs(logFolder:=directoryPath, referenceDate)
                    End Sub
                act.Should().Throw(Of AggregateException)()
                File.Exists(path:=removableLog).Should().BeFalse()
                File.Exists(path:=lockedLog).Should().BeTrue()
            End Using
        Finally
            For Each filePath As String In Directory.GetFiles(path:=directoryPath)
                File.Delete(path:=filePath)
            Next
            Directory.Delete(path:=directoryPath)
        End Try
    End Sub

    <Fact>
    Public Sub GetFallbackLogFiles_MissingDirectory_ReturnsEmpty()
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), $"CareLink-logs-{Guid.NewGuid():N}")

        GetFallbackLogFiles(logFolder:=directoryPath).Should().BeEmpty()
    End Sub

    <Theory>
    <InlineData(LogLevel.InfoLevel, False)>
    <InlineData(LogLevel.VerboseLevel, False)>
    <InlineData(LogLevel.WarningLevel, True)>
    <InlineData(LogLevel.ErrorLevel, True)>
    Public Sub WriteFallbackLog_OnlyPersistsWarningsAndErrors(level As LogLevel, shouldWrite As Boolean)
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), $"CareLink-logs-{Guid.NewGuid():N}")

        Try
            WriteFallbackLog(message:="Test message",
                             level:=level,
                             logFolder:=directoryPath)

            If shouldWrite Then
                Dim files As String() = Directory.GetFiles(path:=directoryPath, searchPattern:="CareLink_Log_*.log")
                files.Should().ContainSingle()
                File.ReadAllText(path:=files(0)).Should().Contain(expected:="Test message")
            Else
                Directory.Exists(path:=directoryPath).Should().BeFalse()
            End If
        Finally
            If Directory.Exists(path:=directoryPath) Then
                For Each filePath As String In Directory.GetFiles(path:=directoryPath)
                    File.Delete(path:=filePath)
                Next
                Directory.Delete(path:=directoryPath)
            End If
        End Try
    End Sub

    <Fact>
    Public Sub WriteFallbackLog_WhenDirectoryCannotBeCreated_RecordsFailure()
        Dim filePath As String = Path.GetTempFileName()
        Try
            WriteFallbackLog(message:="Test message",
                             level:=LogLevel.ErrorLevel,
                             logFolder:=filePath)

            FallbackLogFailure.Should().Contain(expected:="Could not write fallback log")
        Finally
            File.Delete(path:=filePath)
        End Try
    End Sub

End Class
