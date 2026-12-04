' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO

Friend Module PdfPigLegacyTableExtractor

    ''' <summary>
    '''  Reconstructs known legacy fixture tables using PdfPig.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <returns>Tables ordered for the legacy settings parser.</returns>
    ''' <remarks>
    '''  <para>This extractor supports the reviewed fixture layouts, not arbitrary reports.</para>
    ''' </remarks>
    Friend Function ExtractPdfPigLegacyTables(filePath As String) As Dictionary(Of String, StringTable)
        Dim tables As New Dictionary(Of String, StringTable)(Comparer) From {
            {"Maximum Basal Rate", DetectMaximumBasal(filePath, pageNumber:=0)}}
        For index As Integer = 0 To 7
            Dim pageNumber As Integer = If(index < 3,
                                           0,
                                           1)
            Dim pageIndex As Integer = If(index < 3,
                                          index,
                                          index - 3)
            tables.Add(key:=$"24 Hour Total({index + 1})",
                       value:=DetectBasalTotal(filePath,
                                               pageNumber,
                                               index:=pageIndex))
            tables.Add(key:=$"Time U/Hr({index + 1})",
                       value:=MergeTimeAndValue(physical:=DetectBasalScheduleGrid(filePath,
                                                                                  pageNumber,
                                                                                  index:=pageIndex,
                                                                                  includeHeader:=True)))
        Next
        For Each kind As String In {"Bolus Wizard", "Easy Bolus"}
            tables.Add(key:=kind,
                       value:=DetectSettingsBlock(filePath,
                                                  pageNumber:=0,
                                                  kind))
        Next
        For Each kind As String In {"Ratio", "Sensitivity", "Low"}
            tables.Add(key:=$"Time {kind}",
                       value:=MergeTimeAndValue(physical:=DetectBolusScheduleGrid(filePath,
                                                                                  pageNumber:=0,
                                                                                  kind,
                                                                                  includeHeader:=True)))
        Next
        tables.Add(key:="Name Normal",
                   value:=MergePresetBolusCells(physical:=DetectPresetGrid(filePath,
                                                                           pageNumber:=0,
                                                                           kind:="Normal",
                                                                           index:=0,
                                                                           includeHeader:=True)))
        For index As Integer = 0 To 1
            tables.Add(key:=$"Name Rate({index + 1})",
                       value:=MergeTimeAndValue(physical:=DetectPresetGrid(filePath,
                                                                           pageNumber:=0,
                                                                           kind:="Rate",
                                                                           index,
                                                                           includeHeader:=True)))
        Next
        tables.Add(key:="Sensor",
                   value:=DetectSensorBlock(filePath,
                                            pageNumber:=1,
                                            kind:="Sensor"))
        Dim smartGuard As StringTable =
            DetectSensorBlock(filePath,
                              pageNumber:=1,
                              kind:="SmartGuard",
                              allowAbsent:=True)
        If smartGuard IsNot Nothing Then
            tables.Add(key:="SmartGuard",
                       value:=smartGuard)
        End If
        Dim autoCalibration As StringTable =
            DetectSensorBlock(filePath,
                              pageNumber:=1,
                              kind:="Auto Calibration",
                              allowAbsent:=True)
        Dim reminder As StringTable =
            DetectSensorBlock(filePath,
                               pageNumber:=1,
                               kind:="Calibration Reminder",
                               allowAbsent:=True)
        If autoCalibration IsNot Nothing Then
            If reminder IsNot Nothing Then
                If autoCalibration.Rows.Count <> reminder.Rows.Count + 1 Then
                    Throw New InvalidDataException(message:="Ambiguous calibration settings blocks.")
                End If
                For index As Integer = 0 To reminder.Rows.Count - 1
                    If Not autoCalibration.Rows(index:=index + 1).Columns _
                                          .SequenceEqual(second:=reminder.Rows(index).Columns) Then
                        Throw New InvalidDataException(message:="Ambiguous calibration settings blocks.")
                    End If
                Next
            End If
            tables.Add(key:="Auto Calibration",
                       value:=autoCalibration)
        ElseIf reminder IsNot Nothing Then
            tables.Add(key:="Calibration Reminder",
                       value:=reminder)
        End If
        tables.Add(key:="Low Reservoir",
                   value:=DetectSettingsBlock(filePath,
                                              pageNumber:=1,
                                              kind:="Low Reservoir"))
        For Each kind As String In {"High", "Low"}
            tables.Add(key:=$"Start {kind}",
                       value:=MergeTimeAndValue(physical:=DetectAlertGrid(filePath,
                                                                          pageNumber:=1,
                                                                          alertKind:=kind,
                                                                          includeHeader:=True)))
        Next
        For Each kind As String In {"Start", "Time"}
            tables.Add(key:=$"Name {kind}",
                       value:=MergeTimeAndValue(physical:=DetectReminderGrid(filePath,
                                                                             pageNumber:=1,
                                                                             kind,
                                                                             includeHeader:=True)))
        Next
        tables.Add(key:="Block Mode",
                   value:=DetectSettingsBlock(filePath,
                                              pageNumber:=1,
                                              kind:="Block Mode"))
        Return tables
    End Function

End Module
