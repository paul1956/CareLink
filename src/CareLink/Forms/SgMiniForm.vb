' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Media

Public Class SgMiniForm
    Private ReadOnly _form1 As Form1
    Private _alarmPlayedHigh As Boolean
    Private _alarmPlayedLow As Boolean
    Private _currentDelta As Single

    Public Sub New()
        MyBase.New
        Me.InitializeComponent()
    End Sub

    Public Sub New(form1 As Form1)
        MyBase.New
        Me.InitializeComponent()
        _form1 = form1
    End Sub

    Private Shared Function GetLastUpdateMessage() As String
        If PatientData Is Nothing Then
            Return "User Unknown!"
        End If
        Dim firstName As String = PatientData.FirstName
        Dim lastConduitUpdateServerDateTime As Long = PatientData.LastConduitUpdateServerDateTime
        Dim epoch2PumpDateTime As Date = lastConduitUpdateServerDateTime.Epoch2PumpDateTime
        If lastConduitUpdateServerDateTime > 0 Then
            Dim minutes As UInteger =
                CUInt(Math.Round(value:=(LocalPumpTime() - epoch2PumpDateTime).TotalMinutes, digits:=0))

            Return $"{firstName}'s Data Updated {minutes.ToUnits(unit:="Minute")} Ago"
        Else
            Return $"{firstName}'s Data Last Update Time Unknown"
        End If
    End Function

    Private Sub ActiveInsulinTextBox_GotFocus(sender As Object, e As EventArgs) _
        Handles ActiveInsulinTextBox.GotFocus

        Me.HiddenTextBox.Focus()
    End Sub

    Private Sub ChkTopMost_CheckedChanged(sender As Object, e As EventArgs) _
        Handles ChkTopMost.CheckedChanged

        Me.TopMost = Me.ChkTopMost.Checked
    End Sub

    Private Sub CloseButton_Click(sender As Object, e As EventArgs) Handles CloseButton.Click
        _form1.Visible = True
        Me.Hide()
    End Sub

    Private Sub DeltaTextBox_TextChanged(sender As Object, e As EventArgs) Handles DeltaTextBox.TextChanged
        Select Case True
            Case Me.DeltaTextBox.Text = EmptyString
                Me.DeltaTextBox.BackColor = SystemColors.Window
            Case Math.Abs(_currentDelta) < 0.001
                Me.DeltaTextBox.Text = EmptyString
                Me.DeltaTextBox.BackColor = SystemColors.Window

            Case _currentDelta > 0
                Me.DeltaTextBox.ForeColor = Color.Blue
                Me.DeltaTextBox.BackColor = SystemColors.ControlDarkDark

            Case Else
                Me.DeltaTextBox.ForeColor = Color.Orange
                Me.DeltaTextBox.BackColor = SystemColors.Window

        End Select
    End Sub

    Private Sub PlaySoundFromResource(name As String)
        Dim culture As CultureInfo = CultureInfo.CurrentUICulture

        Using player As New SoundPlayer(My.Resources.ResourceManager.GetStream(name, culture))
            player.Play()
        End Using
    End Sub

    Private Sub SgMiniForm_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing
        _form1.Visible = True
    End Sub

    Private Sub SgMiniForm_VisibleChanged(sender As Object, e As EventArgs) Handles MyBase.VisibleChanged
        If Me.Visible Then
            Me.SgTextBox.SelectionLength = 0
        End If

    End Sub

    Private Sub SgMiniWindow_GotFocus(sender As Object, e As EventArgs) _
        Handles MyBase.GotFocus

        Me.HiddenTextBox.Focus()
    End Sub

    Private Sub SgMiniWindow_KeyDown(sender As Object, e As KeyEventArgs) _
        Handles MyBase.KeyDown

        If e.Modifiers = Keys.Alt AndAlso e.KeyCode = Keys.W Then
            _form1.Visible = True
            Me.Hide()
        End If
    End Sub

    Private Sub SgTextBox_GotFocus(sender As Object, e As EventArgs) _
        Handles SgTextBox.GotFocus

        Me.HiddenTextBox.Focus()
    End Sub

    Private Sub UpdateSgAppearance(sgMgdL As Single, sgString As String)
        Select Case True
            Case sgMgdL.IsSgInvalid
                Me.SgTextBox.ForeColor = SystemColors.ControlText
            Case sgMgdL < GetTirLowLimit(asMmolL:=False)
                Me.SgTextBox.ForeColor = Color.Red
                If Not _alarmPlayedLow Then
                    Dim firstName As String = If(PatientData?.FirstName, "Patient")
                    PlayText(textToSpeak:=$"Low alarm for {firstName}, {CurrentSgMsg} {sgString}. Please check levels.")
                    _alarmPlayedLow = True
                End If
                _alarmPlayedHigh = False
            Case sgMgdL <= GetTirHighLimit(asMmolL:=False)
                Me.SgTextBox.ForeColor = Color.Green
                _alarmPlayedHigh = False
                _alarmPlayedLow = False
            Case Else
                Me.SgTextBox.ForeColor = Color.Yellow
                If Not _alarmPlayedHigh Then
                    Dim firstName As String = If(PatientData?.FirstName, "Patient")
                    Dim textToSpeak As String =
                        $"High alarm for {firstName}, {CurrentSgMsg} {sgString}. Please check levels."
                    PlayText(textToSpeak)
                    _alarmPlayedHigh = True
                End If
                _alarmPlayedLow = False
        End Select
    End Sub

    Friend Sub SetCurrentDeltaValue(deltaString As String, delta As Single)
        _currentDelta = delta
        Me.DeltaTextBox.Text =
            If(Not Single.IsFinite(f:=delta) OrElse Math.Abs(value:=delta) < 0.1,
               EmptyString,
               deltaString)
    End Sub

    ''' <summary>
    '''  Updates the mini display from a sensor glucose reading in mg/dL.
    ''' </summary>
    ''' <param name="sgMgdL">The reading in mg/dL, or an invalid value when unavailable.</param>
    Friend Sub SetCurrentSg(sgMgdL As Single)
        Dim updateDisplay As Action =
            Sub()
                Dim sgString As String =
                    If(sgMgdL.IsSgInvalid,
                       "---",
                       sgMgdL.ToNativeSgString())
                Me.SgTextBox.Text = sgString
                Me.UpdateSgAppearance(sgMgdL, sgString)
                Me.Text = GetLastUpdateMessage()
            End Sub

        If Me.InvokeRequired Then
            Me.Invoke(method:=updateDisplay)
        Else
            updateDisplay()
        End If
    End Sub

End Class
