' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Friend Module UpdateSensorHelpers

    <Extension>
    Private Function GetInstinctTimeLeftMessage(SensorDurationHours As Integer) As String
        If SensorDurationHours <= 24 Then
            Return $"{SensorDurationHours} hour{If(SensorDurationHours = 1, String.Empty, "s")}{vbCrLf}left"
        End If
        Dim timeLeft() As String =
            SensorDurationHours.HoursToDaysAndHours(shortHr:=True).Split(separator:=", ")
        Return If(timeLeft.Length = 2,
                  $"{timeLeft(0)}{vbCrLf}{timeLeft(1)}{vbCrLf}left",
                  $"{timeLeft(0)}{vbCrLf}left")
    End Function

    Private Function GetSensorLifeMinutes(sensorDurationMinutes As Integer?) As SensorLifeDisplay
        Return If(Not sensorDurationMinutes.HasValue OrElse sensorDurationMinutes.Value < 0,
                  New SensorLifeDisplay(daysLeft:=String.Empty,
                                        timeLeft:="Unknown",
                                        imageId:=ImageEnum.SensorExpirationUnknown),
                  If(sensorDurationMinutes.Value = 0,
                     New SensorLifeDisplay(daysLeft:=String.Empty,
                                           timeLeft:="Expired",
                                           imageId:=ImageEnum.SensorExpired),
                     New SensorLifeDisplay(daysLeft:="0",
                                           timeLeft:=sensorDurationMinutes.Value.ToUnits(unit:="minute",
                                                                                         separator:=vbCrLf),
                                           imageId:=ImageEnum.SensorLifeNotOK)))
    End Function

    Friend Function GetG4SensorLife(sensorDurationHours As Integer,
                                        sensorDurationMinutes As Integer?) As SensorLifeDisplay
        Select Case sensorDurationHours
            Case Is >= 255
                Return New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:="Unknown",
                                             imageId:=ImageEnum.SensorExpirationUnknown)
            Case Is >= 168
                Return New SensorLifeDisplay(daysLeft:="~7", timeLeft:="7 Days", imageId:=ImageEnum.SensorLifeOK)
            Case Is >= 24
                Dim days As Integer = CInt(Math.Ceiling(a:=sensorDurationHours / 24))
                Return New SensorLifeDisplay(daysLeft:=days.ToString(), timeLeft:=days.ToUnits(unit:="Day"),
                                             imageId:=ImageEnum.SensorLifeOK)
            Case Is > 0
                Return New SensorLifeDisplay(daysLeft:="<1",
                                             timeLeft:=sensorDurationHours.ToUnits(unit:="Hour", separator:=vbCrLf),
                                             imageId:=ImageEnum.SensorLifeNotOK)
            Case Is = 0
                Return GetSensorLifeMinutes(sensorDurationMinutes)
            Case Else
                Return New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:="Unknown",
                                             imageId:=ImageEnum.SensorExpirationUnknown)
        End Select
    End Function

    Friend Function GetInstinctSensorLife(sensorDurationHours As Integer,
                                          sensorDurationMinutes As Integer?) As SensorLifeDisplay
        Select Case sensorDurationHours
            Case Is >= 360
                Return New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:="Unknown",
                                             imageId:=ImageEnum.SensorExpirationUnknown)
            Case Is > 24
                Return New SensorLifeDisplay(daysLeft:=Math.Ceiling(a:=sensorDurationHours / 24).ToString(),
                                             timeLeft:=GetInstinctTimeLeftMessage(sensorDurationHours),
                                             imageId:=ImageEnum.SensorLifeOK)
            Case Is = 0
                Return GetSensorLifeMinutes(sensorDurationMinutes)
            Case Else
                Return New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:="Unknown",
                                             imageId:=ImageEnum.SensorExpirationUnknown)
        End Select
    End Function

    Friend Function GetSimpleraSensorLife(sensorDurationHours As Integer,
                                          sensorDurationMinutes As Integer?) As SensorLifeDisplay
        If sensorDurationHours < 0 OrElse sensorDurationHours >= 360 Then
            Return New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:="Unknown",
                                         imageId:=ImageEnum.SensorExpirationUnknown)
        End If

        If sensorDurationHours = 0 Then
            Return GetSensorLifeMinutes(sensorDurationMinutes)
        End If

        If sensorDurationHours < 24 Then
            Dim timeLeft As String = sensorDurationHours.HoursToDaysAndHours(shortHr:=True)
            Return New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:=$"{timeLeft} left{vbCrLf}in grace period",
                                         imageId:=ImageEnum.SensorExpiringSoon)
        End If

        Dim hoursWithoutGrace As Integer = sensorDurationHours - 24
        Dim daysLeft As String = Math.Ceiling(a:=hoursWithoutGrace / 24).ToString()
        Dim regularTime As String = hoursWithoutGrace.HoursToDaysAndHours(shortHr:=True)
        If sensorDurationHours = 24 AndAlso sensorDurationMinutes.HasValue AndAlso
           sensorDurationMinutes.Value >= 1440 AndAlso sensorDurationMinutes.Value < 1500 Then
            regularTime = (sensorDurationMinutes.Value - 1440).ToUnits(unit:="min")
        End If
        Return New SensorLifeDisplay(daysLeft, timeLeft:=$"{regularTime}{vbCrLf}+ 24 hour{vbCrLf}grace period",
                                     imageId:=ImageEnum.SensorLifeOK)
    End Function

    ''' <summary>
    '''  Updates the sensor life display on the home tab.
    '''  This method updates the sensor days left label and sensor time left
    '''  picture box based on the current sensor duration hours.
    ''' </summary>
    ''' <remarks>
    '''  The sensor days left label is set based on the remaining sensor duration,
    '''  and the sensor time left picture box is updated accordingly.
    ''' </remarks>
    <Extension>
    Friend Sub UpdateSensorLife(f As Form1)
        Dim display As SensorLifeDisplay
        Dim adjustDaysFont As Boolean = False
        Dim haveCGM As Boolean = PatientData.ConduitInRange AndAlso PatientData.CgmInfo IsNot Nothing
        If haveCGM Then
            Dim sensorProductModel As String = PatientData.CgmInfo.SensorProductModel?.Trim()
            Dim hours As Integer = PatientData.SensorDurationHours
            Dim minutes As Integer? = PatientData.SensorDurationMinutes
            If sensorProductModel Is Nothing AndAlso PatientData.CgmInfo.SensorType <> "DISPOSABLE" Then
                display = GetInstinctSensorLife(sensorDurationHours:=hours, sensorDurationMinutes:=minutes)
                adjustDaysFont = True
            ElseIf sensorProductModel Is Nothing OrElse IsSimplera(sensorProductModel) Then
                display = GetSimpleraSensorLife(sensorDurationHours:=hours, sensorDurationMinutes:=minutes)
                adjustDaysFont = True
            Else
                display = GetG4SensorLife(sensorDurationHours:=hours, sensorDurationMinutes:=minutes)
            End If
        Else
            display = New SensorLifeDisplay(daysLeft:=String.Empty, timeLeft:="Unknown",
                                            imageId:=ImageEnum.SensorExpirationUnknown)
        End If

        f.SensorDaysLeftLabel.Text = display.DaysLeft
        f.SensorTimeLeftLabel.Text = display.TimeLeft
        f.SensorTimeLeftPictureBox.UpdatePictureBox(imageId:=display.ImageId)
        If adjustDaysFont Then
            f.SensorDaysLeftLabel.AdjustFontToFitWidth(maxWidth:=70)
        End If
        f.SensorDaysLeftLabel.Visible = f.SensorDaysLeftLabel.Text <> String.Empty
        f.SensorTimeLeftPanel.Visible = PatientData.ConduitInRange
    End Sub

    Friend Structure SensorLifeDisplay

        Friend Sub New(daysLeft As String, timeLeft As String, imageId As ImageEnum)
            Me.DaysLeft = daysLeft
            Me.TimeLeft = timeLeft
            Me.ImageId = imageId
        End Sub

        Friend ReadOnly Property DaysLeft As String
        Friend ReadOnly Property ImageId As ImageEnum
        Friend ReadOnly Property TimeLeft As String
    End Structure

End Module
