' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports Microsoft.VisualBasic.FileIO

Public Class CleanupStaleFilesDialog

    Private Shared Function HasCheckedChildNodes(node As TreeNode) As Boolean
        For Each childNode As TreeNode In node.Nodes
            If childNode.Checked Then
                Return True
            End If
        Next
        Return False
    End Function

    Private Shared Sub SetChildNodes(nodes As TreeNodeCollection, newValue As Boolean)
        For Each node As TreeNode In nodes
            node.Checked = newValue
        Next
    End Sub

    Private Sub Cancel_Button_Click(sender As Object, e As EventArgs) Handles Cancel_Button.Click
        Me.DialogResult = DialogResult.Cancel
        Me.Close()
    End Sub

    Private Sub CleanupStaleFilesDialog_Shown(sender As Object, e As EventArgs) Handles Me.Shown
        Try
            Me.PopulateFileList(errorDirectory:=GetProjectDataDirectory(), logDirectory:=s_fallbackLogFolder)
        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is Security.SecurityException
            RecordFallbackLogFailure(operation:="Could not list cleanup files",
                                     ex)
            MessageBox.Show(owner:=Me,
                            text:=$"Could not list cleanup files: {ex.Message}",
                            caption:="Cleanup error",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)
        End Try
    End Sub

    Friend Sub PopulateFileList(errorDirectory As String, logDirectory As String)
        Dim searchPattern As String = $"{BaseErrorReportName}*.txt"
        Dim errorFiles As String() =
            Directory.GetFiles(path:=errorDirectory, searchPattern)

        Dim logFiles As String() = GetFallbackLogFiles(logFolder:=logDirectory)
        With Me.TreeView1
            .BeginUpdate()
            Try
                .Nodes.Clear()
                .CheckBoxes = True
                AddFileGroup(nodes:= .Nodes, title:="Error Files", files:=errorFiles)
                AddFileGroup(nodes:= .Nodes, title:="Fallback Logs", files:=logFiles)
                .ExpandAll()
            Finally
                .EndUpdate()
            End Try
        End With
    End Sub

    Private Shared Sub AddFileGroup(nodes As TreeNodeCollection, title As String, files As String())
        Dim group As TreeNode = nodes.Add(text:=title)
        For Each filePath As String In files
            Dim node As TreeNode = group.Nodes.Add(text:=Path.GetFileName(path:=filePath))
            node.Tag = filePath
            node.Checked = True
        Next
        group.Checked = group.Nodes.Count > 0
    End Sub

    Private Sub OK_Button_Click(sender As Object, e As EventArgs) Handles OK_Button.Click
        Dim result As DialogResult = Me.OptionalConfirmFileDelete(confirm:=True)
        If result <> DialogResult.None Then
            Me.DialogResult = result
            Me.Close()
        End If
    End Sub

    Private Sub OkDoNotConfirm_Button_Click(sender As Object, e As EventArgs) Handles OkDoNotConfirm_Button.Click
        Dim result As DialogResult = Me.OptionalConfirmFileDelete(confirm:=False)
        If result <> DialogResult.None Then
            Me.DialogResult = result
            Me.Close()
        End If
    End Sub

    ''' <summary>
    '''  Sends selected files to the Recycle Bin, optionally confirming each deletion.
    ''' </summary>
    ''' <param name="confirm">Whether to confirm each deletion.</param>
    ''' <returns>The dialog result, or <see cref="DialogResult.None"/> when deletion fails.</returns>
    Private Function OptionalConfirmFileDelete(confirm As Boolean) As DialogResult
        Dim result As DialogResult = DialogResult.OK
        For Each group As TreeNode In Me.TreeView1.Nodes
            For Each node As TreeNode In group.Nodes
                If Not node.Checked Then
                    Continue For
                End If
                Dim msgBoxResult As MsgBoxResult = MsgBoxResult.Yes
                If confirm Then
                    msgBoxResult = MsgBox(
                        heading:=EmptyString,
                        prompt:=$"File {node.Text} will be deleted are you sure?",
                        buttonStyle:=MsgBoxStyle.YesNoCancel,
                        title:="File Deletion")
                End If
                Select Case msgBoxResult
                    Case MsgBoxResult.Yes
                        Try
                            Dim filePath As String = DirectCast(node.Tag, String)
                            Dim showUI As UIOption = UIOption.OnlyErrorDialogs
                            Dim recycle As RecycleOption = RecycleOption.SendToRecycleBin
                            My.Computer.FileSystem.DeleteFile(file:=filePath,
                                                              showUI,
                                                              recycle)
                            node.Checked = False
                            group.Checked = HasCheckedChildNodes(node:=group)
                        Catch ex As OperationCanceledException
                            Return DialogResult.Cancel
                        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                                   TypeOf ex Is Security.SecurityException
                            MessageBox.Show(owner:=Me,
                                            text:=$"Could not delete {node.Text}: {ex.Message}",
                                            caption:="Cleanup error",
                                            buttons:=MessageBoxButtons.OK,
                                            icon:=MessageBoxIcon.Error)
                            Return DialogResult.None
                        End Try
                    Case MsgBoxResult.Cancel
                        Return DialogResult.Cancel
                    Case MsgBoxResult.No
                        result = DialogResult.Ignore
                End Select
            Next
        Next
        Return result
    End Function

    ''' <summary>
    '''  Handles the AfterCheck event to update parent node check states
    '''  based on the checked state of their child nodes.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">The event data.</param>
    Private Sub TreeView1_AfterCheck(sender As Object, e As TreeViewEventArgs) Handles TreeView1.AfterCheck
        If e.Action <> TreeViewAction.Unknown AndAlso e.Node.Parent IsNot Nothing Then
            e.Node.Parent.Checked = HasCheckedChildNodes(node:=e.Node.Parent)
        End If
    End Sub

    ''' <summary>
    '''  Applies a user-selected group check state to its child nodes.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">The event data.</param>
    Private Sub TreeView1_BeforeCheck(sender As Object, e As TreeViewCancelEventArgs) Handles TreeView1.BeforeCheck
        If e.Node.Parent Is Nothing AndAlso
           (e.Action = TreeViewAction.ByKeyboard OrElse e.Action = TreeViewAction.ByMouse) Then

            SetChildNodes(e.Node.Nodes, newValue:=Not e.Node.Checked)
        End If
    End Sub

End Class
