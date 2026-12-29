' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.RegularExpressions

Public Module LegacyPdfParser
    Private Const AutoCalibrationHeader As String = "Auto Calibration"
    Private Const BasalRatesHeader As String = "Time U/Hr"
    Private Const BloodGlucoseTargetHeader As String = "Time Low"
    Private Const BolusWizardHeader As String = "Bolus Wizard"
    Private Const CalibrationRemindersHeader As String = "Calibration Reminder"
    Private Const CarbohydrateRatiosHeader As String = "Time Ratio"
    Private Const DeviceSettings As String = "Device Settings (1 of 2)"
    Private Const EasyBolusHeader As String = "Easy Bolus"
    Private Const EndReminder As String = " 24 hour Sensor End Reminder"
    Private Const HighAlertsHeader As String = "Start High"
    Private Const InsulinSensitivityHeader As String = "Time Sensitivity"
    Private Const LowAlertsHeader As String = "Start Low"
    Private Const LowReservoirRemindersHeader As String = "Low Reservoir"
    Private Const MaximumBasalRateHeader As String = "Maximum Basal Rate"
    Private Const MissedMealBolusHeader As String = "Name Start"
    Private Const NamedBasalHeader As String = "24 Hour Total"

    Private Const OptionsCaseCulture As RegexOptions =
        RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant

    Private Const PersonalRemindersHeader As String = "Name Time"
    Private Const PresetBolusHeader As String = "Name Normal"
    Private Const PresetTempHeader As String = "Name Rate"
    Private Const Sensor24HourEndReminder As String = "< 24 hour Sensor End Reminder"
    Private Const SensorCustimerEndReminder As String = "Custom Sensor End Reminder setting"
    Private Const SensorHeader As String = "Sensor"
    Private Const SmartGuardHeader As String = "SmartGuard"
    Private Const UtilitiesHeader As String = "Block Mode"

    Private Function GetBasalPatterns(lines As List(Of String)) As List(Of KeyValuePair(Of String, Boolean))
        Dim patterns As New List(Of KeyValuePair(Of String, Boolean))
        For Each line As String In lines
            If Not ((line.Contains(value:="Basal 1") AndAlso line.Contains(value:="Basal 2")) OrElse
                    (line.Contains(value:="Basal 4") AndAlso line.Contains(value:="Basal 5"))) Then
                Continue For
            End If

            Dim matches As MatchCollection = Regex.Matches(input:=line,
                pattern:="\b(Basal [1-5]|Workday|Day Off|Sick Day)\b[ \t]*(\(active\))?",
                options:=OptionsCaseCulture)
            For Each match As Match In matches
                Dim key As String = match.Groups(groupnum:=1).Value
                Dim value As Boolean = match.Groups(groupnum:=2).Success
                patterns.Add(item:=New KeyValuePair(Of String, Boolean)(key, value))
            Next
        Next

        Dim selector As Func(Of KeyValuePair(Of String, Boolean), String) =
            AddressOf DictionaryKey(Of String, Boolean)

        If patterns.Count <> 8 OrElse patterns.Select(selector).Distinct(Comparer).Count() <> 8 Then
            Const message As String =
                "Could not identify the eight legacy basal patterns in the PDF."
            Throw New InvalidDataException(message)
        End If

        Return patterns
    End Function

    Friend Sub ParseLegacyTables(record As PdfSettingsRecord,
                                 tables As Dictionary(Of String, StringTable),
                                 pageText As String,
                                 Optional strictErrors As Boolean = False)
        SetIsValid(record, value:=False)
        record.IsFlex = False
        Dim listOfAllTextLines As List(Of String) = pageText.SplitLines(Trim:=True)

        Dim length As Integer
        Dim startIndex As Integer
        Dim tempString As String

        startIndex = pageText.IndexOf(value:=DeviceSettings)
        If startIndex >= 0 Then
            tempString = pageText.Substring(startIndex:=startIndex + DeviceSettings.Length).TrimStart()
            length = tempString.IndexOf(value:="  ")
            If length > 0 Then
                record.UserName = tempString.Trim().
                                             Substring(startIndex:=0, length).
                                             Trim()
            End If
            If record.UserName.Contains(value:=", ") Then
                Dim split As String() = record.UserName.Split(separator:=", ")
                If split.Length = 2 Then
                    record.UserName = $"{split(1)} {split(0)}"
                End If
            End If
        Else
            record.UserName = "Unknown User"
        End If

        If Not pageText.Contains(value:="Device Settings") Then
            SetIsValid(record, value:=False)
            Return
        End If

        Dim basalPatterns As List(Of KeyValuePair(Of String, Boolean)) =
            GetBasalPatterns(lines:=listOfAllTextLines)
        record.Basal.NamedBasal = New Dictionary(Of String, NamedBasalRecord)(Comparer) From {
            {"Basal 1", New NamedBasalRecord()}, {"Basal 2", New NamedBasalRecord()},
            {"Basal 3", New NamedBasalRecord()}, {"Basal 4", New NamedBasalRecord()},
            {"Basal 5", New NamedBasalRecord()}, {"Workday", New NamedBasalRecord()},
            {"Day Off", New NamedBasalRecord()}, {"Sick Day", New NamedBasalRecord()}}
        For Each pattern As KeyValuePair(Of String, Boolean) In basalPatterns
            record.Basal.NamedBasal(pattern.Key).Active = pattern.Value
        Next

        Dim presetTempKeyIndex As Integer = 0
        For Each kvp As KeyValuePair(Of String, StringTable) In tables
            Dim itemKey As String = kvp.Key
            Try
                Dim sTable As StringTable
                Dim table As StringTable = kvp.Value
                Dim tableHeader As String
                Select Case True
                    Case String.IsNullOrWhiteSpace(value:=itemKey)
                        Continue For

                    Case itemKey.StartsWith(value:=MaximumBasalRateHeader)
                        tableHeader = MaximumBasalRateHeader
                        sTable = table.PdfTableToStringTable(tableHeader)

                        Dim key As String = MaximumBasalRateHeader
                        record.Basal.MaximumBasalRate = sTable.GetSingleLineValue(Of Single)(key, endsWith:="U/Hr")

                    Case itemKey.StartsWith(value:=NamedBasalHeader)
                        Dim tableNumber As Integer = PdfExtractIndex(itemKey)
                        Dim pattern As KeyValuePair(Of String, Boolean) = basalPatterns(index:=tableNumber - 1)
                        record.Basal.NamedBasal(pattern.Key).InitializeFromPdfTable(table, isActive:=pattern.Value)

                    Case itemKey.StartsWith(value:="24-Hour") AndAlso itemKey.EndsWith(value:="Total")
                        Continue For

                    Case itemKey.StartsWith(value:=BolusWizardHeader)
                        tableHeader = BolusWizardHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        Dim bw As New BolusWizardRecord(sTable)
                        bw.InitializeFromStringTable(sTable)
                        record.Bolus.BolusWizard = bw

                    Case itemKey.StartsWith(value:=EasyBolusHeader)
                        tableHeader = EasyBolusHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        Dim eb As New EasyBolusRecord()
                        eb.InitializeFromStringTable(sTable)
                        record.Bolus.EasyBolus = eb

                    Case itemKey.StartsWith(value:=CarbohydrateRatiosHeader)
                        tableHeader = CarbohydrateRatiosHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Bolus.DeviceCarbohydrateRatios.Clear()
                        For Each e As IndexClass(Of StringTable.Row) In
                        sTable.Rows.WithIndex

                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim item As New DeviceCarbRatioRecord()
                            item.InitializeFromRow(row:=e.Value)
                            If Not item.IsValid Then
                                Exit For
                            End If
                            record.Bolus.DeviceCarbohydrateRatios.Add(item)
                        Next

                    Case itemKey.StartsWith(value:=InsulinSensitivityHeader)
                        tableHeader = InsulinSensitivityHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Bolus.InsulinSensitivity.Clear()
                        For Each e As IndexClass(Of StringTable.Row) In
                        sTable.Rows.WithIndex

                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim item As New InsulinSensitivityRecord()
                            item.InitializeFromRow(row:=e.Value)
                            If Not item.IsValid Then
                                Exit For
                            End If
                            record.Bolus.InsulinSensitivity.Add(item)
                        Next

                    Case itemKey.StartsWith(value:=BloodGlucoseTargetHeader)
                        record.Bolus.BloodGlucoseTarget.Clear()
                        tableHeader = BloodGlucoseTargetHeader
                        sTable = table.PdfTableToStringTable(tableHeader)

                        For Each e As IndexClass(Of StringTable.Row) In
                        sTable.Rows.WithIndex

                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim item As New BloodGlucoseTargetRecord()
                            item.InitializeFromRow(row:=e.Value)
                            If Not item.IsValid Then
                                Exit For
                            End If
                            record.Bolus.BloodGlucoseTarget.Add(item)
                        Next

                    Case itemKey.StartsWith(value:=PresetBolusHeader)
                        tableHeader = PresetBolusHeader
                        sTable = table.PdfTableToStringTable(tableHeader)

                        For Each e As IndexClass(Of StringTable.Row) In
                        sTable.Rows.WithIndex

                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim key As String = record.PresetBolus.Keys(index:=e.Index - 1)
                            ' Initialize preset bolus record via extension to centralize parsing logic
                            Dim pb As New PresetBolusRecord()
                            pb.InitializeFromRow(row:=e.Value, key)
                            record.PresetBolus(key) = pb
                        Next

                    Case itemKey.StartsWith(value:=BasalRatesHeader)
                        Dim index As Integer = PdfExtractIndex(itemKey) - 1
                        tableHeader = BasalRatesHeader
                        sTable = table.PdfTableToStringTable(tableHeader)

                        Dim key As String = basalPatterns(index).Key
                        record.Basal.NamedBasal(key).UpdateBasalRates(sTable)
                    Case itemKey.StartsWith(value:=PresetTempHeader)
                        tableHeader = PresetTempHeader
                        sTable = table.PdfTableToStringTable(tableHeader)

                        For Each e As IndexClass(Of StringTable.Row) In
                        sTable.Rows.WithIndex

                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim key As String = record.PresetTemp.Keys(index:=presetTempKeyIndex)
                            presetTempKeyIndex += 1
                            Dim pt As New PresetTempRecord()
                            pt.InitializeFromRow(row:=e.Value, key)
                            record.PresetTemp(key) = pt
                        Next

                    Case itemKey.StartsWith(value:=SmartGuardHeader)
                        tableHeader = SmartGuardHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        If sTable.Rows.Count = 3 Then
                            Dim smartGuard As String = sTable.GetSingleLineValue(Of String)(key:=SmartGuardHeader)
                            Dim sg As New SmartGuardRecord()
                            sg.InitializeFromStringTable(sTable, smartGuard)
                            record.SmartGuard = sg
                        Else
                            Dim smartGuard As String = "Off"
                            For Each s As IndexClass(Of String) In
                            listOfAllTextLines.WithIndex

                                If s.Value.StartsWith(value:=SmartGuardHeader) Then
                                    s.MoveNext()
                                    smartGuard = s.Value.Split(separator:=" ", Options).ToList()(1)
                                    Exit For
                                End If
                            Next
                            Dim sg2 As New SmartGuardRecord()
                            sg2.InitializeFromStringTable(sTable, smartGuard)
                            record.SmartGuard = sg2
                        End If

                    Case itemKey.StartsWith(value:=LowReservoirRemindersHeader)
                        tableHeader = LowReservoirRemindersHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        Dim rmd As New RemindersRecord()
                        rmd.InitializeFromStringTable(sTable)
                        record.Reminders = rmd

                    Case itemKey.StartsWith(value:=HighAlertsHeader)
                        tableHeader = HighAlertsHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        Dim ha As New HighAlertsRecord()
                        ha.InitializeFromStringTable(sTable, listOfAllTextLines)
                        record.HighAlerts = ha

                    Case itemKey.StartsWith(value:=MissedMealBolusHeader)
                        tableHeader = MissedMealBolusHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        For Each e As IndexClass(Of StringTable.Row) In sTable.Rows.WithIndex
                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim key As String = record.Reminders.MissedMealBolus.Keys(index:=e.Index - 1)
                            Dim ms As New MealStartEndRecord()
                            ms.InitializeFromRow(row:=e.Value, key)
                            record.Reminders.MissedMealBolus(key) = ms
                        Next

                    Case itemKey.StartsWith(value:=LowAlertsHeader)
                        tableHeader = LowAlertsHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        Dim la As New LowAlertsRecord()
                        la.InitializeFromStringTable(sTable, listOfAllTextLines)
                        record.LowAlerts = la

                    Case itemKey.StartsWith(value:=SensorHeader)
                        tableHeader = SensorHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        ' Prefer extension-based initialization to centralize parsing logic.
                        record.Sensor = New SensorRecord()
                        record.Sensor.InitializeFromStringTable(sTable)

                    Case itemKey.StartsWith(value:=PersonalRemindersHeader)
                        tableHeader = PersonalRemindersHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        For Each e As IndexClass(Of StringTable.Row) In sTable.Rows.WithIndex
                            If e.IsFirst Then
                                Continue For
                            End If
                            Dim key As String = record.Reminders.PersonalReminders.Keys(index:=e.Index - 1)
                            Dim pr As New PersonalRemindersRecord()
                            pr.InitializeFromRow(row:=e.Value, key)
                            record.Reminders.PersonalReminders(key) = pr
                        Next

                    Case itemKey.StartsWith(value:=CalibrationRemindersHeader)
                        tableHeader = CalibrationRemindersHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Sensor.UpdateCalibrationReminder(sTable)

                    Case itemKey.StartsWith(value:=UtilitiesHeader)
                        tableHeader = UtilitiesHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        Dim ur As New UtilitiesRecord()
                        ur.InitializeFromStringTable(sTable)
                        record.Utilities = ur
                        SetIsValid(record, value:=True)

                    Case itemKey.StartsWith(value:=AutoCalibrationHeader)
                        tableHeader = AutoCalibrationHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Sensor.UpdateCalibrationReminder(sTable)

                    Case itemKey.StartsWith(value:=AutoCalibrationHeader)
                        tableHeader = AutoCalibrationHeader
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Sensor.UpdateCalibrationReminder(sTable)

                    Case itemKey.StartsWith(value:=EndReminder)
                        tableHeader = EndReminder
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Sensor.UpdateCalibrationReminder(sTable)

                    Case itemKey.StartsWith(value:=Sensor24HourEndReminder)
                        tableHeader = Sensor24HourEndReminder
                        sTable = table.PdfTableToStringTable(tableHeader)
                        record.Sensor.SensorEnding.LessThan24Hours =
                            sTable.GetSingleLineValue(Of String)(key:=Sensor24HourEndReminder)
                        Dim result As String =
                            sTable.GetSingleLineValue(Of String)(key:=SensorCustimerEndReminder)
                        Dim state As String = result.Split(separator:=" "c)(0)
                        record.Sensor.SensorEnding.LessThan2State = state
                        If state = "On" Then
                            record.Sensor.SensorEnding.LessThan2 =
                                result.Split(separator:="<"c)(1).Split(separator:="1"c)(0).Trim
                        End If

                    Case Else
                        Throw New UnreachableException(message:=itemKey)
                End Select
            Catch ex As Exception When itemKey.StartsWith(value:=HighAlertsHeader) OrElse
                                       itemKey.StartsWith(value:=MissedMealBolusHeader) OrElse
                                       itemKey.StartsWith(value:=NamedBasalHeader) OrElse
                                       itemKey.StartsWith(value:=BasalRatesHeader)
                SetIsValid(record, value:=False)
                Throw
            Catch ex As Exception
                If strictErrors Then
                    SetIsValid(record, value:=False)
                    Throw
                End If
                Debugger.Break()
            End Try
        Next
        Try
            RequireActiveValidBasal(record.Basal)
        Catch ex As InvalidDataException
            SetIsValid(record, value:=False)
            Throw
        End Try
    End Sub

End Module
