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
    '''  Generates an array mapping each <see cref="SG"/> record index
    '''  to the corresponding limit record index.
    ''' </summary>
    ''' <param name="count">The number of SG records minus one.</param>
    ''' <returns>
    '''  An array of integers where each element represents the index of the limit record
    '''  to be used for the corresponding SG record.
    ''' </returns>
    Private Function GetLimitsList(count As Integer) As Integer()
        Dim limitsIndexList(count) As Integer
        Dim index As Integer
        For index = 0 To LimitRecordsList.Count - 1
            LimitRecordsList(index).Index = index
        Next

        index = 0
        For i As Integer = 0 To limitsIndexList.GetUpperBound(dimension:=0)
            If index + 1 < LimitRecordsList.Count AndAlso LimitRecordsList(index:=index + 1).Index < i Then
                index += 1
            End If
            limitsIndexList(i) = index
        Next
        Return limitsIndexList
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
        Dim limitsIndexList() As Integer =
            GetLimitsList(count:=SgRecords.Count - 1)
        Dim yValue As Single = If(CurrentUser Is Nothing,
                                  0,
                                  CurrentUser.CurrentTarget)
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
                If PatientData.Limits(index:=0).isLowDayNightEnabled Then
                    Dim isDayTime As Boolean =
                        sgListIndex.Value.Timestamp.IsDayTime(limit:=PatientData.Limits(index:=0),
                                                              high:=False)

                    limitsLowValue = If(isDayTime,
                                        PatientData.Limits(index:=0).LowLimit,
                                        PatientData.Limits(index:=0).NightLowLimit)
                Else
                    limitsLowValue = LimitRecordsList(index:=limitsIndexList(sgListIndex.Index)).LowLimit
                End If

                If PatientData.Limits(index:=0).isHighDayNightEnabled Then
                    Dim isDateTime As Boolean =
                        sgListIndex.Value.Timestamp.IsDayTime(limit:=PatientData.Limits(index:=0),
                                                              high:=True)
                    limitsHighValue = If(isDateTime,
                                        PatientData.Limits(index:=0).HighLimit,
                                        PatientData.Limits(index:=0).NightHighLimit)
                Else
                    limitsHighValue = LimitRecordsList(index:=limitsIndexList(sgListIndex.Index)).HighLimit
                End If

                If limitsHighValue <> 0 Then
                    AddLimitPoint(series:=chart.Series(name:=HighLimitSeriesName),
                                  xValue,
                                  yValue:=limitsHighValue)
                End If
                If limitsLowValue <> 0 Then
                    AddLimitPoint(series:=chart.Series(name:=LowLimitSeriesName),
                                  xValue,
                                  yValue:=limitsLowValue)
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

End Module
