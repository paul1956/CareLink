' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class SensorCalendarLayoutTests

    <Theory>
    <InlineData(74, 84)>
    <InlineData(148, 168)>
    Public Sub DaysLabel_StaysCenteredOnCalendarFace(width As Integer, height As Integer)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Try
                    Using owner As New Form1()
                        Dim picture As PictureBox = owner.SensorTimeLeftPictureBox
                        Dim label As Label = owner.SensorDaysLeftLabel
                        label.Parent = picture
                        picture.Size = New Size(width:=width + 1, height)
                        picture.Size = New Size(width, height)

                        Dim centerX As Double = (label.Left + (label.Width / 2.0)) / width
                        Dim centerY As Double = (label.Top + (label.Height / 2.0)) / height
                        centerX.Should().BeInRange(minimumValue:=0.39, maximumValue:=0.43)
                        centerY.Should().BeInRange(minimumValue:=0.5, maximumValue:=0.54)
                        label.ForeColor.Should().Be(expected:=Color.Black)
                        label.TextAlign.Should().Be(expected:=ContentAlignment.MiddleCenter)
                        For Each value As String In {"0", "16", "~7", "<1"}
                            Dim textSize As Size = TextRenderer.MeasureText(text:=value, font:=label.Font)
                            textSize.Width.Should().BeLessThanOrEqualTo(expected:=label.Width)
                        Next
                    End Using
                Catch ex As Exception
                    failure = ex
                End Try
            End Sub

        Dim thread As New Thread(start)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

End Class
