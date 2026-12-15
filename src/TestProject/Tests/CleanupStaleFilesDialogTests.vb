' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Reflection
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class CleanupStaleFilesDialogTests

    <Fact>
    Public Sub PopulateFileList_GroupsReportsAndLogsWithTheirFullPaths()
        Dim root As String = Path.Combine(Path.GetTempPath(), $"CareLink-cleanup-{Guid.NewGuid():N}")
        Dim errorDirectory As String = Path.Combine(root, "errors")
        Dim logDirectory As String = Path.Combine(root, "logs")
        Dim report As String = Path.Combine(errorDirectory, $"{BaseErrorReportName}_test.txt")
        Dim log As String = Path.Combine(logDirectory, "CareLink_Log_test.log")
        Directory.CreateDirectory(path:=errorDirectory)
        Directory.CreateDirectory(path:=logDirectory)
        Try
            File.WriteAllText(path:=report, contents:="report")
            File.WriteAllText(path:=log, contents:="log")
            Dim failure As Exception = Nothing
            Dim thread As New Thread(
                start:=Sub()
                           Try
                               Using dialog As New CleanupStaleFilesDialog()
                                   dialog.PopulateFileList(errorDirectory, logDirectory)
                                   Dim groups As TreeNodeCollection = dialog.TreeView1.Nodes
                                   groups.Count.Should().Be(expected:=2)
                                   groups(index:=0).Text.Should().Be(expected:="Error Files")

                                   Dim tag As String =
                                    DirectCast(groups(index:=0).Nodes(index:=0).Tag, String)
                                   tag.Should().Be(expected:=report)

                                   groups(index:=0).Nodes(index:=0).Checked.Should().BeTrue()
                                   groups(index:=1).Text.Should().Be(expected:="Fallback Logs")
                                   DirectCast(groups(index:=1).Nodes(index:=0).Tag, String).Should().Be(expected:=log)
                                   groups(index:=1).Nodes(index:=0).Checked.Should().BeTrue()
                               End Using
                           Catch ex As Exception
                               failure = ex
                           End Try
                       End Sub)
            thread.SetApartmentState(state:=ApartmentState.STA)
            thread.Start()
            thread.Join()
            If failure IsNot Nothing Then
                ExceptionDispatchInfo.Capture(source:=failure).Throw()
            End If
        Finally
            File.Delete(path:=report)
            File.Delete(path:=log)
            Directory.Delete(path:=errorDirectory)
            Directory.Delete(path:=logDirectory)
            Directory.Delete(path:=root)
        End Try
    End Sub

    <Fact>
    Public Sub FallbackStatus_ReflectsLogsAndLoggingFailures()
        Dim directoryPath As String = Path.Combine(Path.GetTempPath(), $"CareLink-status-{Guid.NewGuid():N}")
        Dim logPath As String = Path.Combine(directoryPath, "CareLink_Log_test.log")
        Directory.CreateDirectory(path:=directoryPath)
        Try
            Dim failure As Exception = Nothing
            Dim start As ThreadStart =
                Sub()
                    Try
                        Using form As New Form1()
                            Const bindingAttr As BindingFlags =
                                BindingFlags.Instance Or BindingFlags.NonPublic
                            Dim field As FieldInfo =
                                GetType(Form1).GetField(name:="_fallbackLogStatus", bindingAttr)
                            Dim status As ToolStripStatusLabel =
                                DirectCast(field.GetValue(obj:=form), ToolStripStatusLabel)
                            form.StatusStrip1.Items.Add(value:=status)

                            form.RefreshFallbackLogStatus(logFolder:=directoryPath,
                                                          failure:=Nothing)
                            status.Available.Should().BeFalse()

                            File.WriteAllText(path:=logPath, contents:="log")
                            form.RefreshFallbackLogStatus(logFolder:=directoryPath,
                                                          failure:=Nothing)
                            status.Available.Should().BeTrue()
                            status.ToolTipText.Should().Contain(expected:="Fallback logs")

                            form.RefreshFallbackLogStatus(logFolder:=logPath,
                                                          failure:=Nothing)
                            status.Available.Should().BeTrue()
                            status.ToolTipText.Should().Contain(expected:="Could not list fallback logs")

                            File.Delete(path:=logPath)
                            form.RefreshFallbackLogStatus(logFolder:=directoryPath,
                                                          failure:=Nothing)
                            status.Available.Should().BeFalse()

                            form.RefreshFallbackLogStatus(logFolder:=directoryPath,
                                                          failure:="write failed")
                            status.Available.Should().BeTrue()
                            status.ToolTipText.Should().Be(expected:="write failed")
                        End Using
                    Catch ex As Exception
                        failure = ex
                    End Try
                End Sub

            Dim thread As New Thread(
                start:=start)
            thread.SetApartmentState(state:=ApartmentState.STA)
            thread.Start()
            thread.Join()
            If failure IsNot Nothing Then
                ExceptionDispatchInfo.Capture(source:=failure).Throw()
            End If
        Finally
            If File.Exists(path:=logPath) Then
                File.Delete(path:=logPath)
            End If
            Directory.Delete(path:=directoryPath)
        End Try
    End Sub

End Class
