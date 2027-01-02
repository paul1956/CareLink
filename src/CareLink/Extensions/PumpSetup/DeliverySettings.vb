' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Friend Module DeliverySettings

    <Extension>
    Friend Sub DeliverySettings1BolusWizardSetup(rtb As RichTextBox, pdf As PdfSettingsRecord)
        Dim format As String = If(pdf.Utilities.TimeFormat.Contains(value:="12"),
                                  "hh:mm tt",
                                  "HH:mm")
        With rtb
            .AppendKeyValue(leftPanel:=True,
                            title:="Bolus Wizard:",
                            value:=$"{pdf.Bolus.BolusWizard.BolusWizard}")
            .AppendNewLine

            Dim count As Integer = pdf.Bolus.DeviceCarbohydrateRatios.Count
            Dim text As String =
                count.ToUnits(unit:=$"{Indent4}Carbohydrate Ratio",
                              suffix:=":",
                              includeValue:=False)

            Call .AppendTextNewFont(text,
                               newFont:=FixedWidthBoldFont,
                               includeNewLine:=True)

            For Each item As CarbRatioRecord In pdf.Bolus.DeviceCarbohydrateRatios.ToCarbRatioList
                .AppendTimeValueRow(startTime:=item.StartTime,
                                    endTime:=item.EndTime,
                                    value:=$"{item.CarbRatio} g/U",
                                    format)
            Next
            .AppendNewLine

            Dim timeUnits As String = pdf.Bolus.BolusWizard.ActiveInsulinTime.ToHoursMinutes()
            With rtb
                .AppendKeyValue(leftPanel:=True,
                                title:="Active Insulin Time:",
                                value:=$"{timeUnits} hr")
                .AppendNewLine
            End With

            count = pdf.Bolus.InsulinSensitivity.Count
            text = count.ToUnits(unit:=$"{Indent4}Insulin Sensitivity Factor",
                                 suffix:=":",
                                 includeValue:=False)
            .AppendTextNewFont(text,
                               newFont:=FixedWidthBoldFont,
                               includeNewLine:=True)
            For Each e As IndexClass(Of InsulinSensitivityRecord) In pdf.Bolus.InsulinSensitivity.WithIndex
                Dim item As InsulinSensitivityRecord = e.Value
                If Not item.IsValid Then
                    Exit For
                End If

                Dim startTime As TimeOnly = item.Time
                Dim endTime As TimeOnly =
                    If(e.IsLast,
                       Midnight,
                       pdf.Bolus.InsulinSensitivity(index:=e.Index + 1).Time)

                Dim sensitivity As String =
                    If(item.Sensitivity < 0.01,
                       "0",
                       item.Sensitivity.RoundToStep().ToString(format:="F1"))

                Dim value As String =
                    $"{sensitivity} {pdf.Bolus.BolusWizard.Units.CarbUnits}/U"
                .AppendTimeValueRow(startTime,
                                    endTime,
                                    value,
                                    format,
                                    indent:=Indent8)
            Next
            .AppendNewLine

            count = pdf.Bolus.BloodGlucoseTarget.Count
            text = count.ToUnits(unit:=$"{Indent4}Blood Glucose Target", suffix:=":", includeValue:=False)
            .AppendTextNewFont(text,
                               newFont:=FixedWidthBoldFont,
                               includeNewLine:=True)
            For Each e As IndexClass(Of BloodGlucoseTargetRecord) In pdf.Bolus.BloodGlucoseTarget.WithIndex
                Dim item As BloodGlucoseTargetRecord = e.Value
                If Not item.IsValid Then
                    .AppendNewLine
                    Exit For
                End If

                Dim startTime As TimeOnly = item.Time
                Dim endTime As TimeOnly =
                    If(e.IsLast,
                       Eleven59,
                       pdf.Bolus.BloodGlucoseTarget(index:=e.Index + 1).Time)

                Dim value As String = $"{item.Low}-{item.High} {pdf.Bolus.BolusWizard.Units.BgUnits}"
                .AppendTimeValueRow(startTime,
                    endTime,
                    value,
                    format,
                    indent:=Indent8)
            Next
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings2BasalPatternSetup(rtb As RichTextBox,
                                                  NamedBasal As Dictionary(Of String, NamedBasalRecord),
                                                  format As String)

        With rtb
            For Each item As KeyValuePair(Of String, NamedBasalRecord) In NamedBasal
                If Not item.Value.IsValid Then
                    Continue For
                End If
                .AppendTextNewFont(text:=$"{Indent4}{item.Key}:",
                                   newFont:=FixedWidthBoldFont,
                                   includeNewLine:=True)
                For Each e As IndexClass(Of BasalRateRecord) In item.Value.BasalRates.WithIndex
                    Dim basalRate As BasalRateRecord = e.Value
                    If Not basalRate.IsValid Then
                        Exit For
                    End If
                    Dim startTime As TimeOnly = basalRate.Time
                    Dim endTime As TimeOnly =
                        If(e.IsLast,
                           Eleven59,
                           item.Value.BasalRates(index:=e.Index + 1).Time)

                    Dim value As String = $"{basalRate.UnitsPerHr:F3} U/hr"
                    .AppendTimeValueRow(startTime,
                        endTime,
                        value,
                        format,
                        indent:=Indent8)
                Next
            Next
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings3MaxBasalBolus(rtb As RichTextBox, pdf As PdfSettingsRecord)
        With rtb
            .AppendKeyValue(leftPanel:=True,
                            title:="Max Basal Rate:",
                            value:=$"{pdf.Basal.MaximumBasalRate} U/hr")
            .AppendKeyValue(leftPanel:=True,
                            title:="Max Bolus:",
                            value:=$"{pdf.Bolus.BolusWizard.MaximumBolus} U")
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings4DualSquareWave(rtb As RichTextBox, DualSquare As DualSquareRecord)
        With rtb
            .AppendKeyValue(leftPanel:=True,
                            title:="Dual:",
                            value:=$"{DualSquare.Dual,3}")
            .AppendKeyValue(leftPanel:=True,
                            title:="Square:",
                            value:=$"{DualSquare.Square,3}")
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings5BolusIncrement(rtb As RichTextBox, BolusIncrement As Single)
        With rtb
            Dim bolusIncrementText As String =
                If(Single.IsNaN(f:=BolusIncrement),
                                "---",
                                $"{BolusIncrement:F3} U")
            .AppendKeyValue(leftPanel:=True,
                            title:="Increment:",
                            value:=bolusIncrementText.TrimEnd(trimChar:="0"c))
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings6BolusSpeed(rtb As RichTextBox, bolusSpeed As String)
        With rtb
            .AppendKeyValue(leftPanel:=True,
                            title:="Bolus Speed:",
                            value:=$"{bolusSpeed}")
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings7PresetBolusSetup(rtb As RichTextBox,
                                                 PresetBolus As Dictionary(Of String, PresetBolusRecord))
        With rtb
            Dim firstFound As Boolean = False
            For Each item As KeyValuePair(Of String, PresetBolusRecord) In PresetBolus
                If item.Value.IsValid Then
                    If Not firstFound Then
                        .AppendTextWithSymbol(text:=$"Menu>{Gear}>Delivery Settings > Preset Bolus Setup")
                        firstFound = True
                    End If
                    .AppendTextNewFont(text:=$"{Indent4}{item.Key}:",
                                       newFont:=FixedWidthBoldFont)
                Else
                    Continue For
                End If
                Dim bolusType As String = If(item.Value.BolusTypeNormal,
                                             "Normal",
                                             "Square")
                Dim text As String =
                    $"{Indent4}Bolus: {item.Value.Bolus}{Indent4}Type: {bolusType}"
                .AppendTextNewFont(text, newFont:=FixedWidthFont)
                If Not item.Value.BolusTypeNormal Then
                    text = $"{Indent4}Duration: {item.Value.Duration} hr"
                    .AppendTextNewFont(text, newFont:=FixedWidthFont)
                End If
                .AppendNewLine
            Next
            .AppendNewLine
        End With
    End Sub

    <Extension>
    Friend Sub DeliverySettings8PresetTempSetup(rtb As RichTextBox, PresetTemp As Dictionary(Of String, PresetTempRecord))
        With rtb
            Dim firstFound As Boolean = False
            For Each item As KeyValuePair(Of String, PresetTempRecord) In PresetTemp
                If item.Value.IsValid Then
                    If Not firstFound Then
                        .AppendTextWithSymbol(text:=$"Menu>{Gear}>Delivery Settings > Preset Temp Setup")
                        firstFound = True
                    End If
                    .AppendTextNewFont(text:=$"{Indent4}{item.Key}:", newFont:=FixedWidthBoldFont)
                Else
                    Continue For
                End If
                .AppendTextNewFont(text:=$"{Indent4}{item.Key}:", newFont:=FixedWidthBoldFont)
                Dim presetTempRecord As PresetTempRecord = item.Value
                If presetTempRecord.IsValid Then
                    Dim text As String = $"{Indent4}{Indent4}{presetTempRecord.PresetAmount}"
                    .AppendTextNewFont(text, newFont:=FixedWidthFont)
                    Dim duration As TimeSpan = presetTempRecord.Duration
                    Dim durationText As String = duration.ToFormattedTimeSpan(unit:="U/hr")
                    text = $"{Indent4}Duration:{Indent4}{durationText.Trim}"
                    .AppendTextNewFont(text, newFont:=FixedWidthFont, includeNewLine:=True)
                Else
                    .AppendNewLine
                End If
            Next
            .AppendNewLine
        End With
    End Sub

End Module
