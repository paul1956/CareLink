' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Public Module AlertSettings

    Private Function FormatSnoozeDuration(duration As TimeSpan?) As String
        Return If(duration.HasValue,
                  duration.Value.ToString(format:="h\:mm"),
                  "N/A")
    End Function

    <Extension>
    Friend Sub AlertSettings1HighAlert(rtb As RichTextBox, pdf As PdfSettingsRecord, Optional format As String = Nothing)
        If Not pdf.IsFlex Then
            If pdf.HighAlerts.HighAlert.Count = 0 Then
                rtb.AppendKeyValue(leftPanel:=False, title:="High Alerts:", value:="No alert rows")
                If pdf.HighAlerts.SnoozeOn IsNot Nothing Then
                    rtb.AppendKeyValue(leftPanel:=False,
                                       title:="Snooze:",
                                       value:=$"{pdf.HighAlerts.SnoozeOn} {FormatSnoozeDuration(duration:=pdf.HighAlerts.SnoozeTime)}")
                End If
            End If
            For Each alert As HighAlertRecord In pdf.HighAlerts.HighAlert
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Start:",
                                   value:=alert.Start.FromTimeOnly(format))
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="High Limit:",
                                   value:=$"{alert.HighLimit} {alert.ValueUnits}")
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Alert Before High:",
                                   value:=alert.AlertBeforeHigh)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Time Before High:",
                                   value:=alert.TimeBeforeHigh)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Alert on High:",
                                   value:=alert.AlertOnHigh)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Rise Alert:",
                                   value:=alert.RiseAlert)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Rise Alert Limit:",
                                   value:=$"{alert.RaiseLimit}")
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Snooze:",
                                   value:=$"{alert.SnoozeOn} {FormatSnoozeDuration(alert.SnoozeTime)}")
                rtb.AppendNewLine()
            Next
            Return
        End If
        With rtb
            Dim h1 As HighAlertRecord =
                pdf.HighAlerts.HighAlert(index:=0)
            Dim h2 As HighAlertRecord =
                pdf.HighAlerts.HighAlert(index:=1)
            .AppendKeyValue(leftPanel:=False,
                            title:="",
                            value:=h1.Name,
                            secondValue:=h2.Name)
            .AppendKeyValue(leftPanel:=False,
                            title:="",
                            value:=h1.Start.FromTimeOnly(format),
                            secondValue:=h2.Start.FromTimeOnly(format))
            .AppendKeyValue(leftPanel:=False,
                            title:=$"Alert Before High:",
                            value:=$"{h1.AlertBeforeHigh}",
                            secondValue:=$"{h2.AlertBeforeHigh}")
            .AppendKeyValue(leftPanel:=False,
                            title:=$"Alert on High:",
                            value:=$"{h1.AlertOnHigh}",
                            secondValue:=$"{h2.AlertOnHigh}")
            .AppendKeyValue(leftPanel:=False,
                            title:=$"Rise Alert:",
                            value:=h1.RiseAlert,
                            secondValue:=h2.RiseAlert)
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub AlertSettings2LowAlert(rtb As RichTextBox, pdf As PdfSettingsRecord, Optional format As String = Nothing)
        If Not pdf.IsFlex Then
            If pdf.LowAlerts.LowAlert.Count = 0 Then
                rtb.AppendKeyValue(leftPanel:=False, title:="Low Alerts:", value:="No alert rows")
            End If
            For Each alert As LowAlertRecord In pdf.LowAlerts.LowAlert

                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Start:",
                                   value:=alert.Start.FromTimeOnly(format))
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Low Limit:",
                                   value:=$"{alert.LowLimit} {alert.ValueUnits}")
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Suspend:",
                                   value:=alert.Suspend)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Alert on Low:",
                                   value:=alert.AlertOnLow)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Alert Before Low:",
                                   value:=alert.AlertBeforeLow)
                rtb.AppendKeyValue(leftPanel:=False,
                                   title:="Resume Basal Alert:",
                                   value:=alert.ResumeBasalAlert)
                rtb.AppendNewLine()
            Next
            rtb.AppendKeyValue(leftPanel:=False,
                               title:="Carb Units:",
                               value:=pdf.Bolus.BolusWizard.Units.CarbUnits)
            rtb.AppendKeyValue(leftPanel:=False,
                               title:="BG Units:",
                               value:=pdf.Bolus.BolusWizard.Units.BgUnits)
            Return
        End If
        With rtb
            Dim l1 As LowAlertRecord =
                pdf.LowAlerts.LowAlert(index:=0)
            Dim l2 As LowAlertRecord =
                pdf.LowAlerts.LowAlert(index:=1)

            .AppendKeyValue(leftPanel:=False,
                            title:="",
                            value:=l1.Name,
                            secondValue:=l2.Name,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="",
                            value:=l1.Start.FromTimeOnly(format),
                            secondValue:=l2.Start.FromTimeOnly(format),
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Fall Alert on Low:",
                            value:=l1.FallAlert,
                            secondValue:=l2.FallAlert,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Alert on Low:",
                            value:=l1.AlertOnLow,
                            secondValue:=l2.AlertOnLow,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Alert Before Low:",
                            value:=l1.AlertBeforeLow,
                            secondValue:=l2.AlertBeforeLow,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Max Volume At Night:",
                            value:=l1.MaxVolumeAtNight,
                            secondValue:=l2.MaxVolumeAtNight,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Snooze Duration:",
                            value:=l1.SnoozeDuration,
                            secondValue:=l2.SnoozeDuration,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Suspend Limit:",
                            value:=l1.SuspendLimit,
                            secondValue:=l2.SuspendLimit,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Suspend Before Low:",
                            value:=l1.SuspendBeforeLow,
                            secondValue:=l2.SuspendBeforeLow,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Alert For Suspend Before Low:",
                            value:=l1.AlertForSuspendBeforeLow,
                            secondValue:=l2.AlertForSuspendBeforeLow,
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:="Suspend on Low:",
                            value:=l1.SuspendOnLow,
                            secondValue:=l2.SuspendOnLow,
                            indent:=Indent4)

            If l1.ValueUnits Is Nothing Then
                ' its Flex
                .AppendKeyValue(leftPanel:=False,
                                title:=$"Carb Units:",
                                value:=$"Grams",
                                indent:=Indent4)

                .AppendKeyValue(leftPanel:=False,
                                title:=$"BG Units:",
                                value:=l1.SuspendLimit.Split(separator:=" ")(1),
                                indent:=Indent4)
                Exit Sub
            End If

            Dim valueUnits As String() = l1.ValueUnits.Split(separator:=",")
            .AppendKeyValue(leftPanel:=False,
                            title:=$"Carb Units:",
                            value:=$"{valueUnits(0)}",
                            indent:=Indent4)

            .AppendKeyValue(leftPanel:=False,
                            title:=$"BG Units:",
                            value:=$"{valueUnits(1)}",
                            indent:=Indent4)

            ' legacy property names for compatibility with existing code
            If Not pdf.IsFlex Then
                .AppendKeyValue(leftPanel:=False,
                                title:="Resume Basal Alert:",
                                value:=l1.ResumeBasalAlert,
                                secondValue:=l2.ResumeBasalAlert,
                                indent:=Indent4)

                .AppendKeyValue(leftPanel:=False,
                                title:=$"Suspend:",
                                value:=l1.Suspend,
                                secondValue:=l2.Suspend,
                                indent:=Indent4)
            End If

            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub AlertSettings4Reminders(rtb As RichTextBox, pdf As PdfSettingsRecord)
        With rtb
            Dim symbol As String = Gear
            .AppendKeyValue(leftPanel:=False,
                            title:="Low Reservoir Warning:",
                            value:=$"{pdf.Reminders.LowReservoirWarning}")
            .AppendKeyValue(leftPanel:=False,
                            title:="Type:",
                            value:="Units")
            .AppendKeyValue(leftPanel:=False,
                            title:="Units:",
                            value:=$"{pdf.Reminders.Amount}")
            .AppendNewLine

            .AppendTextWithSymbol(text:=$"Menu>{Gear}>Alert Settings>Reminders > Set Change", symbol)
            Dim setChange As AlertRecord = pdf.Reminders.SetChange
            Dim duration As String = If(setChange.OnOff.Equals(value:="Off", ComparisonType),
                                        String.Empty,
                                        If(setChange.Duration.Days > 0,
                                           MinutesToDaysHoursMinutes(totalMinutes:=CInt(setChange.Duration.TotalMinutes)),
                                           setChange.Duration.ToFormattedTimeSpan(unit:="hr")))
            .AppendKeyValue(leftPanel:=False,
                            title:="Set Change:",
                            value:=setChange.OnOff,
                            secondValue:=duration)
            .AppendNewLine

            If IsFlexFit() Then
                .AppendTextWithSymbol(text:=$"Menu>{Gear}>Alert Settings>Reminders > Sensor Ending", symbol)

                .AppendKeyValue(leftPanel:=False,
                                title:="Less than 24 hours:",
                                value:=$"{pdf.Sensor.SensorEnding.LessThan24HoursState}")

                .AppendKeyValue(leftPanel:=False,
                                title:="Less than 12 hours:",
                                value:=pdf.Sensor.SensorEnding.LessThan12HoursState)
                .AppendNewLine
            End If

            Dim text As String
            If Not pdf.IsFlex Then
                .AppendTextWithSymbol(text:=$"Menu>{Gear}>Alert Settings>Reminders > Bolus BG Check", symbol)
                .AppendKeyValue(leftPanel:=False,
                                title:="Reminder:",
                                value:=$"{pdf.Reminders.BolusBgCheck}")
                .AppendNewLine

                text = $"Menu>{Gear}>Alert Settings>Reminders > Sensor Info"
                .AppendTextWithSymbol(text, symbol)

                Dim sensorRecord As SensorRecord = pdf.Sensor
                .AppendKeyValue(leftPanel:=False,
                                title:="Sensor On:",
                                value:=sensorRecord.SensorOn)
                If Not pdf.IsFlex Then
                    .AppendKeyValue(leftPanel:=False,
                                    title:="AutoCalibration",
                                    value:=sensorRecord.AutoCalibration)
                    .AppendKeyValue(leftPanel:=False,
                                    title:="Calibration Reminder",
                                    value:=sensorRecord.CalibrationReminder,
                                    secondValue:=sensorRecord.CalibrationReminderTime)
                End If
            End If

            If Not pdf.IsFlex Then
                text = $"Menu>{Gear}>Alert Settings>Reminders > Missed Meal"
                .AppendTextWithSymbol(text, symbol)
                For Each item As KeyValuePair(Of String, MealStartEndRecord) In pdf.Reminders.MissedMealBolus
                    .AppendKeyValue(leftPanel:=False,
                                    title:=item.Key,
                                    value:=item.Value.Start,
                                    secondValue:=item.Value.End)
                Next
                .AppendNewLine()

                text = $"Menu>{Gear}>Alert Settings>Reminders > Personal"
                .AppendTextWithSymbol(text, symbol)
                For Each item As KeyValuePair(Of String, PersonalRemindersRecord) In pdf.Reminders.PersonalReminders
                    .AppendKeyValue(leftPanel:=False,
                                    title:=item.Key,
                                    value:=item.Value.Time)
                Next
                .AppendNewLine
            End If

        End With
    End Sub

End Module
