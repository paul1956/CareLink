' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices
Imports System.Threading
Imports System.Windows.Forms.DataVisualization.Charting

''' <summary>
'''  Provides extension methods and helpers for plotting marker data points
'''  and treatment markersSorted on charts.
''' </summary>
Friend Module PlotMarkers
    Private s_insulinVialTiny As Bitmap = Nothing
    Private s_mealImage As Bitmap = Nothing
    Private s_notesImage As Bitmap = Nothing
    Private s_timeChangedImage As Bitmap = Nothing

    Friend ReadOnly Property InsulinVialTiny As Bitmap
        Get
            Dim bmp As Bitmap = s_insulinVialTiny
            If bmp Is Nothing Then
                Dim newBmp As Bitmap = GetBitmapFromCache(imageId:=ImageEnum.InsulinVialTiny)
                If Interlocked.CompareExchange(location1:=s_insulinVialTiny,
                                               value:=newBmp,
                                               comparand:=Nothing) IsNot Nothing Then
                    Try
                        newBmp.Dispose()
                    Catch
                    End Try
                End If
            End If
            Return s_insulinVialTiny
        End Get
    End Property

    Friend ReadOnly Property MealImage As Bitmap
        Get
            Dim bmp As Bitmap = s_mealImage
            If bmp Is Nothing Then
                Dim newBmp As Bitmap = GetBitmapFromCache(imageId:=ImageEnum.MealImage)
                If Interlocked.CompareExchange(location1:=s_mealImage,
                                               value:=newBmp,
                                               comparand:=Nothing) IsNot Nothing Then
                    ' Another thread won the race; dispose our extra
                    Try
                        newBmp.Dispose()
                    Catch
                    End Try
                End If
            End If
            Return s_mealImage
        End Get
    End Property

    Friend ReadOnly Property NoteImage As Bitmap
        Get
            Dim bmp As Bitmap = s_notesImage
            If bmp Is Nothing Then
                Dim newBmp As Bitmap = GetBitmapFromCache(imageId:=ImageEnum.NoteImage)
                If Interlocked.CompareExchange(location1:=s_notesImage,
                                               value:=newBmp,
                                               comparand:=Nothing) IsNot Nothing Then
                    Try
                        newBmp.Dispose()
                    Catch
                    End Try
                End If
            End If
            Return s_notesImage
        End Get
    End Property

    Friend ReadOnly Property TimeChangedImage As Bitmap
        Get
            Dim bmp As Bitmap = s_timeChangedImage
            If bmp Is Nothing Then
                Dim newBmp As Bitmap = GetBitmapFromCache(imageId:=ImageEnum.TimeChanged)
                If Interlocked.CompareExchange(location1:=s_timeChangedImage,
                                               value:=newBmp,
                                               comparand:=Nothing) IsNot Nothing Then
                    Try
                        newBmp.Dispose()
                    Catch
                    End Try
                End If
            End If
            Return s_timeChangedImage
        End Get
    End Property

    ''' <summary>
    '''  Adds a calibration point to the marker series.
    ''' </summary>
    ''' <param name="seriesPts">The collection of data points to add to.</param>
    ''' <param name="markerOA">The OADate timestamp for the marker.</param>
    ''' <param name="f">The numeric SG value.</param>
    ''' <param name="item">The marker entry containing calibration data.</param>
    <Extension>
    Private Sub AddCalibrationPt(seriesPts As DataPointCollection, markerOA As OADate, f As Single, item As Marker)
        seriesPts.AddMarkerPt(markerOA, f, markerColor:=Color.Red)
        Dim status As Boolean = item.Data.DataValues.CalibrationSuccess
        Dim calibrationStatus As String = If(status, "accepted", "not accepted")
        Dim unitValue As String = item.Data.DataValues.UnitValue.RoundSg().ToString
        seriesPts.Last.Tag = $"Blood Glucose: Calibration {calibrationStatus}: {unitValue} {BgUnits}"
    End Sub

    ''' <summary>
    '''  Adds a generic marker point to the marker series with the specified color
    '''  and formatting.
    ''' </summary>
    ''' <param name="seriesPts">The collection of data points to add to.</param>
    ''' <param name="markerOA">The OADate timestamp for the marker.</param>
    ''' <param name="f">The single numeric value for the marker.</param>
    ''' <param name="markerColor">The color to use for the marker.</param>
    <Extension>
    Private Sub AddMarkerPt(seriesPts As DataPointCollection, markerOA As OADate, f As Single, markerColor As Color)
        seriesPts.AddXY(xValue:=markerOA, yValue:=f)
        seriesPts.Last.BorderColor = markerColor
        seriesPts.Last.Color = Color.FromArgb(alpha:=5, baseColor:=markerColor)
        seriesPts.Last.MarkerBorderWidth = 3
        seriesPts.Last.MarkerSize = 8
        seriesPts.Last.MarkerStyle = MarkerStyle.Circle
    End Sub

    ''' <summary>
    '''  Adds a sensor glucose (SG) reading point to the marker series.
    ''' </summary>
    ''' <param name="seriesPts">The collection of data points to add to.</param>
    ''' <param name="markerOA">The OADate timestamp for the marker.</param>
    ''' <param name="f">The numeric SG value.</param>
    '''
    <Extension>
    Private Sub AddSgReadingPoint(seriesPts As DataPointCollection, markerOA As OADate, f As Single)
        seriesPts.AddMarkerPt(markerOA, f, markerColor:=Color.DarkOrange)
        If Not Single.IsNaN(f) Then
            seriesPts.Last.Tag = $"Blood Glucose: Not used for calibration: {f} {BgUnits}"
        End If
    End Sub

    ''' <summary>
    '''  Adjusts the X-axis start time based on the last time change record.
    ''' </summary>
    ''' <param name="axisX">The X-axis to adjust.</param>
    ''' <param name="lastTimeChangeRecord">
    '''  The last time change record to use for adjustment.
    ''' </param>
    <Extension>
    Private Sub AdjustXAxisStartTime(ByRef axisX As Axis, lastTimeChangeRecord As TimeChange)
        Dim latestTime As Date = If(lastTimeChangeRecord.DisplayTime > lastTimeChangeRecord.Timestamp,
                                    lastTimeChangeRecord.DisplayTime,
                                    lastTimeChangeRecord.Timestamp)

        axisX.IntervalOffset = (latestTime - s_sgRecords(index:=0).Timestamp).TotalMinutes
        axisX.IntervalOffsetType = DateTimeIntervalType.Minutes
    End Sub

    ''' <summary>
    '''  Gets the Y value for insulin plotting based on the current blood glucose (SG) records and the unit system.
    ''' </summary>
    ''' <returns>
    '''  The Y value for insulin plotting suitable for display scale, adjusted to mmol/L or mg/dL units.
    ''' </returns>
    Private Function GetInsulinYValue() As Single
        ' Selector function to extract blood glucose value (sg) from SG records
        Dim selector As Func(Of SG, Single) = Function(sgRecord As SG)
                                                  Return sgRecord.Sg
                                              End Function

        ' Calculate max blood glucose value from the records, offset by 2 for padding
        Dim maxYscaled As Single = s_sgRecords.Max(selector) + 2

        ' Handle case where maxYscaled is NaN (no valid records)
        If maxYscaled.IsSgInvalid Then
            ' Return default plotting Y value based on unit system
            Return If(NativeMmolL,
                      330 / MmolLUnitsDivisor,
                      330)
        End If

        Dim noRecords As Boolean = s_sgRecords.Count = 0
        If NativeMmolL Then
            ' Calculate Y value for mmol/L scale with fallback defaults and minimum thresholds
            Return If(noRecords OrElse maxYscaled > 330 / MmolLUnitsDivisor,
                      342 / MmolLUnitsDivisor, ' Upper default if no records or max is larger than scale max
                      Math.Max(maxYscaled, 260 / MmolLUnitsDivisor))
        Else
            ' Calculate Y value for mg/dL scale with fallback defaults and minimum thresholds
            Return If(noRecords OrElse maxYscaled > 330,
                      342, ' Upper default for no records or large values
                      Math.Max(maxYscaled, 260)) ' Use max with minimum threshold
        End If
    End Function

    Private Function GetNoteYValue() As Single
        Dim noteOffset As Single =
            If(NativeMmolL,
               25 / MmolLUnitsDivisor,
               25)
        Dim noteRow As Single = GetInsulinYValue() + noteOffset
        Return noteRow
    End Function

    ''' <summary>
    '''  Returns a tooltip string for a given basal delivery type and amount.
    ''' </summary>
    ''' <param name="type">The type of basal delivery.</param>
    ''' <param name="amount">The amount delivered.</param>
    ''' <returns>A formatted tooltip string.</returns>
    Private Function GetToolTip(type As String, amount As Single) As String
        Dim minBasalMsg As String = EmptyString
        If amount.IsMinBasal() Then
            minBasalMsg = "Min "
        End If

        Select Case type
            Case "AUTO_BASAL_DELIVERY"
                Return $"{minBasalMsg}Auto Basal: {amount}U"
            Case "MANUAL_BASAL_DELIVERY"
                Return $"{minBasalMsg}Manual Basal: {amount}U"
            Case Else
                Stop
                Return $"{minBasalMsg}Basal: {amount}U"
        End Select
    End Function

    ''' <summary>
    '''  Plots all markersSorted on the specified chart, including insulin, meal,
    '''  and time change markersSorted.
    ''' </summary>
    ''' <param name="pageChart">The chart to plot markersSorted on.</param>
    ''' <param name="timeChangeSeries">The series used for time change markersSorted.</param>
    ''' <param name="markerInsulinDictionary">
    '''  Dictionary to store insulin marker positions.
    ''' </param>
    ''' <param name="markerMealDictionary">Dictionary to store meal marker positions.</param>
    ''' <param name="markerOtherDictionary">Dictionary to store other marker positions.</param>
    ''' <param name="memberName">
    '''  Optional. The name of the calling member, automatically supplied by the compiler.
    ''' </param>
    ''' <param name="sourceLineNumber">
    '''  Optional. The line number in the source file at which the method is called,
    '''  automatically supplied by the compiler.
    ''' </param>
    <Extension>
    Friend Sub PlotMarkers(pageChart As Chart,
                           timeChangeSeries As Series,
                           markerInsulinDictionary As Dictionary(Of OADate, Double),
                           markerMealDictionary As Dictionary(Of OADate, Double),
                           markerOtherDictionary As Dictionary(Of OADate, Double),
                           markerTimeChangedDictionary As Dictionary(Of OADate, Double),
                           <CallerMemberName> Optional memberName As String = Nothing,
                           <CallerLineNumber()> Optional sourceLineNumber As Integer = 0)

        Dim lastTimeChangeRecord As TimeChange = Nothing
        markerInsulinDictionary.Clear()
        markerMealDictionary?.Clear()
        markerOtherDictionary?.Clear()
        markerTimeChangedDictionary?.Clear()
        Dim bolusRow As Single = GetYMaxNativeMmolL()
        Dim insulinRow As Single = GetInsulinYValue()
        Dim noteRow As Single = GetNoteYValue()
        Dim yMinNativeMmolL As Single = GetYMinNativeMmolL()
        Dim keySelector As Func(Of Marker, Date) =
            Function(m As Marker) As Date
                Return m.Timestamp
            End Function
        Dim markersSorted As IOrderedEnumerable(Of Marker) =
            AllMarkers.OrderBy(keySelector).
                       ThenByDescending(keySelector:=
                           Function(m As Marker) As String
                               Return m.Type
                           End Function)
        Dim lastMarkerType As String = ""
        For Each markerWithIndex As IndexClass(Of Marker) In markersSorted.ToList().WithIndex()
            Dim item As Marker = markerWithIndex.Value
            Try
                Dim markerDateTimestamp As Date = item.GetMarkerTimestamp
                Dim markerOADateTime As New OADate(asDate:=markerDateTimestamp)

                Dim f As Single = item.Data.DataValues.UnitValue
                If Not Single.IsNaN(f) Then
                    f = Math.Min(val1:=bolusRow, val2:=f)
                    f = Math.Max(val1:=yMinNativeMmolL, val2:=f)
                End If
                Dim markerSeriesPoints As DataPointCollection =
                    pageChart.Series(name:=MarkerSeriesName).Points
                Select Case item.Type
                    Case "BG_READING"
                        If Not Single.IsNaN(f) Then
                            markerSeriesPoints.AddSgReadingPoint(markerOA:=markerOADateTime, f)
                            lastMarkerType = "BG_READING"
                        End If
                    Case "INSULIN"
                        Select Case item.Data.DataValues.ActivationType
                            Case "AUTOCORRECTION"
                                Dim amount As Single =
                                    item.Data.DataValues.DeliveredFastAmount.RoundToStep()
                                Dim tag As String =
                                    $"Auto Correction: {item.Data.DataValues.DeliveredFastAmount.RoundToStep()}U"
                                pageChart.Series(name:=BasalSeriesName).
                                          PlotBasalSeries(markerOADateTime,
                                                          amount,
                                                          bolusRow,
                                                          insulinRow,
                                                          legendText:="Auto Correction",
                                                          DrawFromBottom:=False,
                                                          tag)
                            Case "MANUAL", "RECOMMENDED", "UNDETERMINED"
                                Dim baseColor As Color

                                Dim value As Integer = CInt(GetInsulinYValue())
                                Dim autoCorrection As Single =
                                   item.Data.DataValues.DeliveredFastAmount.RoundToStep()
                                If lastMarkerType = "BG_READING" AndAlso autoCorrection.AlmostZero Then
                                    lastMarkerType = ""
                                    Continue For
                                End If
                                lastMarkerType = ""
                                If markerInsulinDictionary.TryAdd(key:=markerOADateTime, value) Then
                                    Dim yValue As Double = GetInsulinYValue() - If(NativeMmolL, 0.555, 10)
                                    markerSeriesPoints.AddXY(xValue:=markerOADateTime, yValue)
                                    markerSeriesPoints.Last.MarkerBorderWidth = 2
                                    baseColor = Color.Black
                                    markerSeriesPoints.Last.MarkerBorderColor = Color.FromArgb(alpha:=10, baseColor)
                                    markerSeriesPoints.Last.MarkerSize = 20
                                    markerSeriesPoints.Last.MarkerStyle = MarkerStyle.Square
                                    If Not Single.IsNaN(GetInsulinYValue()) Then
                                        baseColor = Color.LightBlue
                                        markerSeriesPoints.Last.Color = Color.FromArgb(alpha:=30, baseColor)
                                        markerSeriesPoints.Last.Tag = $"Bolus: {autoCorrection}U"
                                    End If
                                End If
                        End Select
                    Case "CALIBRATION"
                        markerSeriesPoints.AddCalibrationPt(markerOA:=markerOADateTime, f, item)
                    Case "AUTO_BASAL_DELIVERY"
                        Dim amount As Single =
                            item.Data.DataValues.BolusAmount.RoundToStep()
                        pageChart.Series(name:=BasalSeriesName).
                                  PlotBasalSeries(markerOADateTime,
                                                  amount,
                                                  bolusRow,
                                                  insulinRow,
                                                  legendText:="Basal Series",
                                                  DrawFromBottom:=False,
                                                  tag:=GetToolTip(item.Type, amount))
                    Case "MANUAL_BASAL_DELIVERY"
                        Dim amount As Single =
                            item.Data.DataValues.BolusAmount.RoundToStep()
                        pageChart.Series(name:=BasalSeriesName).
                                  PlotBasalSeries(markerOADateTime,
                                                  amount,
                                                  bolusRow,
                                                  insulinRow,
                                                  legendText:="Basal Series",
                                                  DrawFromBottom:=False,
                                                  tag:=GetToolTip(item.Type, amount))
                    Case "MEAL"
                        If markerMealDictionary Is Nothing Then
                            Continue For
                        End If
                        If markerMealDictionary.TryAdd(key:=markerOADateTime, value:=yMinNativeMmolL) Then
                            Dim height As Double =
                                If(NativeMmolL,
                                   MealImage.Height / 2 / MmolLUnitsDivisor,
                                   MealImage.Height / 2)
                            markerSeriesPoints.AddXY(xValue:=markerOADateTime, yValue:=yMinNativeMmolL + height)
                            Dim markerColor As Color = Color.FromArgb(alpha:=90, baseColor:=Color.Yellow)
                            markerSeriesPoints.Last.Color = markerColor
                            markerSeriesPoints.Last.MarkerBorderWidth = 2
                            markerSeriesPoints.Last.MarkerBorderColor = markerColor
                            markerSeriesPoints.Last.MarkerSize = 28
                            markerSeriesPoints.Last.MarkerStyle = MarkerStyle.Square
                            Dim amount As Integer =
                                CInt(Math.Round(item.Data.DataValues.Amount))
                            markerSeriesPoints.Last.Tag = $"Meal:{amount} {GetCarbDefaultUnit()}"
                        End If
                    Case "TIME_CHANGE"
                        With pageChart.Series(name:=TimeChangeSeriesName).Points
                            lastTimeChangeRecord = New TimeChange(item, recordNumber:=1)
                            markerOADateTime = New OADate(asDate:=lastTimeChangeRecord.Timestamp)
                            .AddXY(xValue:=markerOADateTime, yValue:=0)
                            .AddXY(xValue:=markerOADateTime, yValue:=bolusRow)
                            .AddXY(xValue:=markerOADateTime, yValue:=Double.NaN)
                            markerTimeChangedDictionary?.Add(key:=markerOADateTime, value:=bolusRow)
                        End With
                    Case "LOW_GLUCOSE_SUSPENDED"
                        Dim timeOrderedMarkers As SortedDictionary(Of OADate, Single)
                        If PatientData.ConduitSensorInRange AndAlso CurrentPdf?.IsValid AndAlso Not InAutoMode Then
                            timeOrderedMarkers = GetManualBasalValues(markerWithIndex)
                            For Each kvp As KeyValuePair(Of OADate, Single) In timeOrderedMarkers
                                Dim tag As String =
                                    $"Manual Basal: {kvp.Value.RoundToStep()}U"
                                pageChart.Series(name:=BasalSeriesName).
                                          PlotBasalSeries(markerOADateTime:=kvp.Key,
                                                          amount:=kvp.Value,
                                                          bolusRow,
                                                          insulinRow,
                                                          legendText:="Basal Series",
                                                          DrawFromBottom:=False,
                                                          tag)
                            Next
                        End If
                    Case "OTHER"
                        If markerOtherDictionary Is Nothing Then Continue For
                        Dim notes As String =
                            item.Data.DataValues.Notes
                        Dim y As Double = GetNoteYValue() - If(NativeMmolL, 0.555, 10)
                        If markerOtherDictionary.TryAdd(key:=markerOADateTime, value:=noteRow) Then
                            Dim height As Double =
                                If(NativeMmolL,
                                   NoteImage.Height / MmolLUnitsDivisor,
                                   NoteImage.Height)
                            markerSeriesPoints.AddXY(xValue:=markerOADateTime, yValue:=noteRow)
                            Dim markerColor As Color = Color.FromArgb(alpha:=10, baseColor:=Color.Black)
                            markerSeriesPoints.Last.Color = markerColor
                            markerSeriesPoints.Last.MarkerBorderWidth = 2
                            markerSeriesPoints.Last.MarkerBorderColor = markerColor
                            markerSeriesPoints.Last.MarkerSize = 20
                            markerSeriesPoints.Last.MarkerStyle = MarkerStyle.Square
                            markerSeriesPoints.Last.Tag = $"Note: {notes}"
                        End If
                    Case "RESERVOIR_SET_CHANGE"
                        ' Ignore here, handled elsewhere
                    Case Else
                        Stop
                End Select
            Catch innerException As Exception
                Stop
                Dim str As String = innerException.DecodeException()
                Dim message As String = $"{str} exception in {memberName} at {sourceLineNumber}"
                Throw New ApplicationException(message, innerException)
            End Try
        Next
        If TimeChangeMarkers.Count > 0 Then
            timeChangeSeries.IsVisibleInLegend = True
            Const name As String = NameOf(ChartArea)
            pageChart.ChartAreas(name).AxisX.AdjustXAxisStartTime(lastTimeChangeRecord)
            pageChart.Legends(index:=0).CustomItems.Last.Enabled = True
        Else
            timeChangeSeries.IsVisibleInLegend = False
            pageChart.Legends(index:=0).CustomItems.Last.Enabled = False
        End If
    End Sub

    ''' <summary>
    '''  Plots treatment markersSorted on the specified treatment chart,
    '''  including insulin and meal markersSorted.
    ''' </summary>
    ''' <param name="chart">The chart to plot treatment markersSorted on.</param>
    ''' <param name="treatmentTimeChangeSeries">
    '''  The series used for time change markersSorted in the treatment chart.
    ''' </param>
    ''' <param name="memberName">
    '''  Optional. The name of the calling member, automatically supplied by the compiler.
    ''' </param>
    ''' <param name="sourceLineNumber">
    '''  Optional. The line number in the source file at which the
    '''  method is called, automatically supplied by the compiler.
    ''' </param>
    <Extension>
    Friend Sub PlotTreatmentMarkers(
        chart As Chart,
        treatmentTimeChangeSeries As Series,
        <CallerMemberName> Optional memberName As String = Nothing,
        <CallerLineNumber()> Optional sourceLineNumber As Integer = 0)

        Dim lastTimeChangeRecord As TimeChange = Nothing
        s_treatmentMarkersInsulin.Clear()
        s_treatmentMarkersMeal.Clear()
        s_treatmentMarkersTimeChanged.Clear()
        For Each markerWithIndex As IndexClass(Of Marker) In AllMarkers.WithIndex()
            Try
                Dim item As Marker = markerWithIndex.Value
                Dim markerDateTime As Date = item.GetMarkerTimestamp
                Dim markerOADate As New OADate(asDate:=markerDateTime)
                Dim markerOADateTime As New OADate(asDate:=item.GetMarkerTimestamp)
                Dim markerSeriesPoints As DataPointCollection = chart.Series(name:=MarkerSeriesName).Points
                Dim markerBorderColor As Color
                Select Case item.Type
                    Case "AUTO_BASAL_DELIVERY"
                        Dim amount As Single =
                            item.Data.DataValues.BolusAmount.RoundToStep()
                        With chart.Series(name:=BasalSeriesName)
                            .PlotBasalSeries(markerOADateTime,
                                             amount,
                                             bolusRow:=MaxBasalPerDose,
                                             insulinRow:=TreatmentInsulinRow,
                                             legendText:="Basal Series",
                                             DrawFromBottom:=True,
                                             tag:=GetToolTip(item.Type, amount))

                        End With

                    Case "BG_READING"

                    Case "CALIBRATION"

                    Case "INSULIN"
                        Select Case item.Data.DataValues.ActivationType
                            Case "AUTOCORRECTION"
                                Dim amount As Single =
                                    item.Data.DataValues.DeliveredFastAmount.RoundToStep()
                                chart.Series(name:=BasalSeriesName).
                                    PlotBasalSeries(markerOADateTime,
                                                    amount,
                                                    bolusRow:=MaxBasalPerDose,
                                                    insulinRow:=TreatmentInsulinRow,
                                                    legendText:="Auto Correction",
                                                    DrawFromBottom:=True,
                                                    tag:=$"Auto Correction: {amount}U")
                            Case "MANUAL", "RECOMMENDED", "UNDETERMINED"
                                If item.Data.DataValues.ActivationType = "RECOMMENDED" Then
                                    Dim amount As Single =
                                        item.Data.DataValues.DeliveredFastAmount.RoundToStep()
                                    If amount.AlmostZero Then
                                        Continue For
                                    End If
                                End If
                                If s_treatmentMarkersInsulin.TryAdd(key:=markerOADateTime,
                                                                    value:=TreatmentInsulinRow) Then

                                    markerSeriesPoints.AddXY(xValue:=markerOADateTime, yValue:=TreatmentInsulinRow)
                                    Dim lastDataPoint As DataPoint = markerSeriesPoints.Last
                                    If Double.IsNaN(GetInsulinYValue()) Then
                                        lastDataPoint.Color = Color.Transparent
                                        lastDataPoint.MarkerSize = 0
                                    Else
                                        lastDataPoint.Color = Color.FromArgb(alpha:=30, baseColor:=Color.LightBlue)
                                        markerBorderColor = Color.FromArgb(alpha:=10, baseColor:=Color.Black)
                                        Dim singleValue As Single =
                                            item.Data.DataValues.DeliveredFastAmount.RoundToStep()
                                        Dim text As String =
                                            If(singleValue.AlmostZero,
                                               "Calibraion Only!",
                                               $"Bolus {singleValue}U")
                                        CreateCallout(chart,
                                                      lastDataPoint,
                                                      markerBorderColor,
                                                      text)
                                    End If
                                Else
                                    Stop
                                End If
                            Case Else
                                Stop
                        End Select

                    Case "LOW_GLUCOSE_SUSPENDED"
                        If PatientData.ConduitSensorInRange AndAlso
                            CurrentPdf?.IsValid AndAlso
                            Not InAutoMode Then

                            For Each kvp As KeyValuePair(Of OADate, Single) In GetManualBasalValues(markerWithIndex)
                                Dim tag As String = $"Manual Basal: {kvp.Value.RoundToStep()}U"
                                chart.Series(name:=BasalSeriesName).PlotBasalSeries(
                                    markerOADateTime:=kvp.Key,
                                    amount:=kvp.Value,
                                    bolusRow:=MaxBasalPerDose,
                                    insulinRow:=TreatmentInsulinRow,
                                    legendText:=BasalSeriesName,
                                    DrawFromBottom:=True,
                                    tag)
                            Next
                        End If

                    Case "MANUAL_BASAL_DELIVERY"
                        Dim amount As Single =
                            item.Data.DataValues.BolusAmount.RoundToStep()
                        chart.Series(name:=BasalSeriesName).
                            PlotBasalSeries(markerOADateTime,
                                            amount,
                                            bolusRow:=MaxBasalPerDose,
                                            insulinRow:=TreatmentInsulinRow,
                                            legendText:="Basal Series",
                                            DrawFromBottom:=True,
                                            tag:=GetToolTip(item.Type, amount))

                    Case "MEAL"
                        Dim value As Single = CSng(TreatmentInsulinRow * 0.95).RoundToStep()
                        If s_treatmentMarkersMeal.TryAdd(key:=markerOADateTime, value:=0) Then
                            markerSeriesPoints.AddXY(xValue:=markerOADateTime, yValue:=value)
                            markerBorderColor = Color.FromArgb(alpha:=10, baseColor:=Color.Yellow)
                            Dim amount As Integer =
                                CInt(item.Data.DataValues.Amount.RoundToStep())
                            CreateCallout(chart,
                                          lastDataPoint:=markerSeriesPoints.Last,
                                          markerBorderColor,
                                          text:=$"Meal {amount} {GetCarbDefaultUnit()}")
                        End If

                    Case "OTHER"
                        ' Ignore here

                    Case "TIME_CHANGE"
                        With chart.Series(name:=TimeChangeSeriesName)
                            lastTimeChangeRecord = New TimeChange(item, recordNumber:=1)
                            markerOADateTime = New OADate(asDate:=lastTimeChangeRecord.Timestamp)
                            .Points.AddXY(xValue:=markerOADateTime, yValue:=0)
                            .Points.AddXY(xValue:=markerOADateTime, yValue:=TreatmentInsulinRow)
                            .Points.AddXY(xValue:=markerOADateTime, yValue:=Double.NaN)
                        End With

                    Case "RESERVOIR_SET_CHANGE"
                        ' Ignore here

                    Case Else
                        Stop
                End Select
            Catch innerException As Exception
                Stop
                Dim str As String = innerException.DecodeException()
                Dim local As String = NameOf(PlotTreatmentMarkers)
                Dim message As String = $"{str} exception in {local} at {memberName} line {sourceLineNumber}"
                Throw New ApplicationException(message, innerException)
            End Try
        Next
        chart.Annotations.Last.BringToFront()

        If TimeChangeMarkers.Count <> 0 Then
            treatmentTimeChangeSeries.IsVisibleInLegend = True
            chart.ChartAreas(name:=NameOf(ChartArea)).AxisX.AdjustXAxisStartTime(lastTimeChangeRecord)
            chart.Legends(index:=0).CustomItems.Last.Enabled = True
        Else
            treatmentTimeChangeSeries.IsVisibleInLegend = False
            chart.Legends(index:=0).CustomItems.Last.Enabled = False
        End If
    End Sub

    ''' <summary>
    ''' Dispose module-level cached marker bitmaps.
    ''' Call during shutdown to avoid leaking GDI objects.
    ''' </summary>
    Public Sub CleanUpMarkers()
        Try
            If s_mealImage IsNot Nothing Then
                Try : s_mealImage.Dispose() : Catch : End Try
                s_mealImage = Nothing
            End If
        Catch
        End Try

        Try
            If s_notesImage IsNot Nothing Then
                Try : s_notesImage.Dispose() : Catch : End Try
                s_notesImage = Nothing
            End If
        Catch
        End Try

        Try
            If s_insulinVialTiny IsNot Nothing Then
                Try : s_insulinVialTiny.Dispose() : Catch : End Try
                s_insulinVialTiny = Nothing
            End If
        Catch
        End Try
    End Sub

End Module
