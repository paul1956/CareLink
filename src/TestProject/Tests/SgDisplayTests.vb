' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing
Imports System.Globalization
Imports System.Reflection
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class SgDisplayTests

    Private Const BindingAttr As BindingFlags =
        BindingFlags.Instance Or BindingFlags.NonPublic

    <Theory>
    <InlineData(False, "en-US", "70", "180")>
    <InlineData(True, "en-US", "3.9", "10.0")>
    <InlineData(True, "fr-FR", "3,9", "10,0")>
    Public Sub MiniDisplay_UsesRawReadingsForColorsAndLocalizedText(asMmolL As Boolean,
                                                                    cultureName As String,
                                                                    lowText As String,
                                                                    highText As String)
        Dim action As Action =
            Sub()
                Using units As New TestNativeUnitsScope()
                    TestNativeUnitsScope.SetUnits(asMmolL)
                    Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(name:=cultureName)
                    Using display As New SgMiniForm()
                        display.SetCurrentSg(sgMgdL:=70.0F)
                        display.SgTextBox.Text.Should().Be(expected:=lowText)
                        display.SgTextBox.ForeColor.Should().Be(expected:=Color.Green)

                        GetType(SgMiniForm).GetField(name:="_alarmPlayedLow", BindingAttr) _
                                           .SetValue(obj:=display, value:=True)
                        display.SetCurrentSg(sgMgdL:=69.9F)
                        display.SgTextBox.ForeColor.Should().Be(expected:=Color.Red)
                        If asMmolL Then
                            display.SgTextBox.Text.Should().Be(expected:=lowText)
                        End If

                        display.SetCurrentSg(sgMgdL:=180.0F)
                        display.SgTextBox.Text.Should().Be(expected:=highText)
                        display.SgTextBox.ForeColor.Should().Be(expected:=Color.Green)
                        GetType(SgMiniForm).GetField(name:="_alarmPlayedHigh", BindingAttr) _
                                           .SetValue(obj:=display, value:=True)
                        display.SetCurrentSg(sgMgdL:=180.1F)
                        display.SgTextBox.ForeColor.Should().Be(expected:=Color.Yellow)
                        If asMmolL Then
                            display.SgTextBox.Text.Should().Be(expected:=highText)
                        End If

                        display.SetCurrentSg(sgMgdL:=Single.NaN)
                        display.SgTextBox.Text.Should().Be(expected:="---")
                        display.SgTextBox.ForeColor.Should().Be(expected:=SystemColors.ControlText)
                        display.SetCurrentSg(sgMgdL:=-1)
                        display.SgTextBox.Text.Should().Be(expected:="---")
                        display.SetCurrentSg(sgMgdL:=0)
                        display.SgTextBox.Text.Should().Be(expected:="---")
                        display.SgTextBox.ForeColor.Should().Be(expected:=SystemColors.ControlText)
                    End Using
                End Using
            End Sub

        RunOnSta(
            action:=action)
    End Sub

    <Fact>
    Public Sub Notification_UsesMgdLHistoryAndLocalizedNegativeTrend()
        Dim action As Action =
            Sub()
                Using units As New TestNativeUnitsScope()
                    TestNativeUnitsScope.SetUnits(asMmolL:=True)
                    Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR")
                    PatientData.ConduitInRange = True
                    Dim previousSgMgdL As Single = s_lastSgMgdL
                    Try
                        s_lastSgMgdL = 180
                        Using form As New Form1()
                            GetType(Form1).GetMethod(name:="UpdateNotifyIcon", BindingAttr) _
                                          .Invoke(obj:=form, parameters:={162.0F})
                            form.NotifyIcon1.Text.Should().Contain(expected:="Last SG 9,0")
                            form.TrendValueLabel.Text.Should().Be(expected:="-1,0")
                            Dim mini As SgMiniForm = DirectCast(
                                           GetType(Form1).GetField(name:="_sgMiniDisplay", BindingAttr) _
                                                         .GetValue(obj:=form), SgMiniForm)
                            mini.DeltaTextBox.Text.Should().Be(expected:="-1,0")
                            mini.DeltaTextBox.ForeColor.Should().Be(expected:=Color.Orange)
                            s_lastSgMgdL.Should().Be(expected:=162.0F)
                        End Using
                    Finally
                        s_lastSgMgdL = previousSgMgdL
                    End Try
                End Using
            End Sub
        RunOnSta(action)
    End Sub

    <Theory>
    <InlineData(69.9F, "Yellow")>
    <InlineData(70.0F, "Green")>
    <InlineData(180.0F, "Green")>
    <InlineData(180.1F, "Red")>
    Public Sub Notification_UsesMgdLThresholdsInMmolMode(sgMgdL As Single, expectedColor As String)
        Dim action As Action =
            Sub()
                Using units As New TestNativeUnitsScope()
                    TestNativeUnitsScope.SetUnits(asMmolL:=True)
                    PatientData.ConduitInRange = True
                    Dim previousSgMgdL As Single = s_lastSgMgdL
                    Try
                        s_lastSgMgdL = 100
                        Using form As New Form1()
                            GetType(Form1).GetField(name:="_showBalloonTip", BindingAttr) _
                                                     .SetValue(obj:=form, value:=False)
                            GetType(Form1).GetMethod(name:="UpdateNotifyIcon", BindingAttr) _
                                                     .Invoke(obj:=form, parameters:={sgMgdL})
                            form.TrendValueLabel.ForeColor.Should().Be(expected:=Color.FromName(expectedColor))
                        End Using
                    Finally
                        s_lastSgMgdL = previousSgMgdL
                    End Try
                End Using
            End Sub
        RunOnSta(action)
    End Sub

    <Theory>
    <InlineData(0.0F)>
    <InlineData(Single.NaN)>
    Public Sub Notification_IgnoresMissingReadings(sgMgdL As Single)
        Dim action As Action =
            Sub()
                Using units As New TestNativeUnitsScope()
                    Dim previousSgMgdL As Single = s_lastSgMgdL
                    Try
                        s_lastSgMgdL = 100
                        Using form As New Form1()
                            form.TrendValueLabel.Text = "unchanged"
                            PatientData = Nothing
                            GetType(Form1).GetMethod(name:="UpdateNotifyIcon", BindingAttr) _
                                          .Invoke(obj:=form, parameters:={sgMgdL})
                            form.TrendValueLabel.Text.Should().Be(expected:="unchanged")
                            s_lastSgMgdL.Should().Be(expected:=100.0F)
                        End Using
                    Finally
                        s_lastSgMgdL = previousSgMgdL
                    End Try
                End Using
            End Sub
        RunOnSta(action)
    End Sub

    Private Shared Sub RunOnSta(action As Action)
        Dim failure As Exception = Nothing
        Dim thread As New Thread(
           start:=Sub()
                      Try
                          action()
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
    End Sub

End Class
