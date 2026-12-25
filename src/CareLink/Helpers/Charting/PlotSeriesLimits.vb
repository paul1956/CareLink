' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices
Imports System.Windows.Forms.DataVisualization.Charting

Friend Module PlotSeriesLimits

    ''' <summary>
    ''' Plots the high and low limit series on the specified chart.
    '''  This method adds points to the chart's series for high and low limits
    '''  based on the provided limit records and SG records.
    '''  It ensures that the series are plotted correctly, including handling
    '''  cases where the limit values change between consecutive SG records.
    ''' </summary>
    ''' <param name="chart">The <see cref="Chart"/> control to plot onto.</param>
    ''' <param name="targetSgOnly">
    '''  If <see langword="True"/>, only the target SG line is plotted;
    '''  if <see langword="False"/>, high and low limits are also plotted.
    ''' </param>
    ''' </summary>
    ''' <param name="series"></param>
    ''' <param name="xValue"></param>
    ''' <param name="yValue"></param>
    Private Sub AddLimitPoint(series As Series, xValue As OADate, yValue As Single)
        With series.Points
            If .Count > 0 AndAlso .Last.YValues(0) <> yValue Then
                .AddXY(xValue, yValue:= .Last.YValues(0))
                Dim separatorIndex As Integer = .AddXY(xValue, yValue)

                With .Item(index:=separatorIndex)
                    .IsEmpty = True
                    .Color = Color.Transparent
                End With
            End If

            .AddXY(xValue, yValue)
        End With
    End Sub

    ''' <summary>
    '''  Selects the most recent limit for each reading, carrying forward independent high and low values.
    ''' </summary>
    ''' <param name="limits">The nonempty collection of limit records.</param>
    ''' <param name="readings">The sensor glucose records to match.</param>
    ''' <returns>The applicable limit for each reading, in reading order.</returns>
    Private Function GetLimitsList(limits As List(Of Limit), readings As List(Of SG)) As List(Of EffectiveLimit)
        Dim keySelector As Func(Of Limit, Date) =
            Function(limit As Limit)
                Return limit.Timestamp
            End Function
        Dim orderedLimits As List(Of Limit) = limits.OrderBy(keySelector).ToList()
        Dim effectiveLimits As New List(Of EffectiveLimit)(capacity:=orderedLimits.Count)
        Dim highValue As Single = 0
        Dim lowValue As Single = 0
        For Each limit As Limit In orderedLimits
            If limit.HighLimit <> 0 Then highValue = limit.HighLimit
            If limit.LowLimit <> 0 Then lowValue = limit.LowLimit
            effectiveLimits.Add(item:=New EffectiveLimit(record:=limit, highValue, lowValue))
        Next

        Dim result As New List(Of EffectiveLimit)(capacity:=readings.Count)
        For Each reading As SG In readings
            Dim timestamp As Date = reading.Timestamp
            Dim lower As Integer = 0
            Dim upper As Integer = effectiveLimits.Count - 1
            While lower < upper
                Dim middle As Integer = lower + ((upper - lower + 1) \ 2)
                If effectiveLimits(index:=middle).Record.Timestamp <= timestamp Then
                    lower = middle
                Else
                    upper = middle - 1
                End If
            End While
            result.Add(item:=effectiveLimits(index:=lower))
        Next
        Return result
    End Function

    ''' <summary>
    '''  Plots the SG (sensor glucose) target line and, optionally,
    '''  the high and low limit lines on the specified chart.
    ''' </summary>
    ''' <param name="chart">The <see cref="Chart"/> control to plot onto.</param>
    ''' <param name="targetSgOnly">
    '''  If <see langword="True"/>, only the target SG line is plotted;
    '''  if <see langword="False"/>, high and low limits are also plotted.
    ''' </param>
    ''' <remarks>
    '''  This method uses the global lists <see cref="SgRecords"/> and
    '''  <see cref="LimitRecordsList"/> to determine the data points for plotting.
    '''  It adds points to the chart's series for target SG, high limit, and low limit.
    ''' </remarks>
    ''' <exception cref="ApplicationException">If an error occurs while plotting.</exception>
    <Extension>
    Friend Sub PlotHighLowLimitsAndTargetSg(chart As Chart, targetSgOnly As Boolean)
        If LimitRecordsList.Count = 0 Then
            Exit Sub
        End If
        For index As Integer = 0 To LimitRecordsList.Count - 1
            LimitRecordsList(index).Index = index
        Next
        Dim limitsForReadings As List(Of EffectiveLimit) =
            GetLimitsList(limits:=LimitRecordsList,
                          readings:=SgRecords)
        Dim yValue As Single = If(CurrentUser Is Nothing,
                                  0,
                                  CurrentUser.CurrentTarget).ScaleSg()
        If Not yValue.AlmostZero() Then
            chart.Series(name:=TargetSgSeriesName).Points.AddXY(
                xValue:=SgRecords(index:=0).GetOaDateTime(),
                yValue)
            chart.Series(name:=TargetSgSeriesName).Points.AddXY(
                xValue:=SgRecords.Last.GetOaDateTime(),
                yValue)
        End If

        If targetSgOnly OrElse PatientData.Limits Is Nothing Then
            Exit Sub
        End If

        For Each sgListIndex As IndexClass(Of SG) In SgRecords.WithIndex()
            Dim xValue As OADate = sgListIndex.Value.GetOaDateTime()
            Try
                Dim limitsHighValue As Single
                Dim limitsLowValue As Single
                Dim effective As EffectiveLimit =
                    limitsForReadings(index:=sgListIndex.Index)
                Dim limit As Limit = effective.Record
                If limit.isLowDayNightEnabled Then
                    Dim isDayTime As Boolean =
                        sgListIndex.Value.Timestamp.IsDayTime(limit, high:=False)

                    limitsLowValue = If(isDayTime,
                                        effective.LowValue,
                                        limit.NightLowLimit)
                Else
                    limitsLowValue = effective.LowValue
                End If

                If limit.isHighDayNightEnabled Then
                    Dim isDayTime As Boolean =
                        sgListIndex.Value.Timestamp.IsDayTime(limit, high:=True)
                    limitsHighValue = If(isDayTime,
                                         effective.HighValue,
                                         limit.NightHighLimit)
                Else
                    limitsHighValue = effective.HighValue
                End If

                If limitsHighValue <> 0 Then
                    AddLimitPoint(series:=chart.Series(name:=HighLimitSeriesName),
                                  xValue,
                                  yValue:=limitsHighValue.ScaleSg())
                End If
                If limitsLowValue <> 0 Then
                    AddLimitPoint(series:=chart.Series(name:=LowLimitSeriesName),
                                  xValue,
                                  yValue:=limitsLowValue.ScaleSg())
                End If
                yValue = If(NativeMmolL,
                            7.8F,
                            140.0F)
                chart.Series(name:=HighTiTRSeriesName).Points.AddXY(xValue, yValue)
            Catch innerException As Exception
                Debugger.Break()
                Dim str As String = innerException.DecodeException()
                Dim local As String = NameOf(PlotHighLowLimitsAndTargetSg)
                Dim message As String = $"{str} exception while plotting Limits in {local}"
                Throw New ApplicationException(message, innerException)
            End Try
        Next
    End Sub

    Private Structure EffectiveLimit
        Public ReadOnly HighValue As Single
        Public ReadOnly LowValue As Single
        Public ReadOnly Record As Limit

        Public Sub New(record As Limit, highValue As Single, lowValue As Single)
            Me.Record = record
            Me.HighValue = highValue
            Me.LowValue = lowValue
        End Sub

    End Structure
End Module
