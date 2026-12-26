' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing
Imports System.Globalization
Imports System.Runtime.ExceptionServices
Imports System.Text.Json
Imports System.Threading
Imports System.Windows.Forms
Imports System.Windows.Forms.DataVisualization.Charting
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class ChartLifecycleTests

    Private Shared Function RoundMmolForComparison(value As Double) As Double
        Return Math.Round(value, digits:=If(value < 10, 1, 0), mode:=MidpointRounding.AwayFromZero)
    End Function

    Private Shared Sub VerifyGlucoseAxis(area As ChartArea, asMmolL As Boolean)
        Dim axis As Axis = area.AxisY2
        Dim interval As Double = If(asMmolL, 50.0 / CDbl(MmolLUnitsDivisor), 50.0)
        axis.Minimum.Should().BeApproximately(expectedValue:=interval, precision:=0.000001)
        axis.Maximum.Should().BeApproximately(expectedValue:=interval * 8, precision:=0.000001)
        axis.MajorGrid.Interval.Should().BeApproximately(expectedValue:=interval, precision:=0.000001)
        axis.MajorTickMark.Interval.Should().BeApproximately(expectedValue:=interval, precision:=0.000001)
        axis.CustomLabels.Count.Should().Be(expected:=16)
        For i As Integer = 0 To 7
            Dim mgdl As Double = (i + 1) * 50.0
            Dim mmol As Double = mgdl / CDbl(MmolLUnitsDivisor)
            Dim primary As CustomLabel = axis.CustomLabels(index:=i * 2)
            Dim secondary As CustomLabel = axis.CustomLabels(index:=(i * 2) + 1)
            Dim position As Double = interval * (i + 1)
            Dim primaryPosition As Double = (primary.FromPosition + primary.ToPosition) / 2
            Dim secondaryPosition As Double = (secondary.FromPosition + secondary.ToPosition) / 2
            primaryPosition.Should().BeApproximately(expectedValue:=position, precision:=0.000001)
            secondaryPosition.Should().BeApproximately(expectedValue:=position, precision:=0.000001)
            Dim primaryValue As Double = If(asMmolL, mmol, mgdl)
            Dim secondaryValue As Double = If(asMmolL, mgdl, mmol)
            primary.Text.Should().Be(expected:=primaryValue.ToString(format:=If(asMmolL, "0.0", "0"),
                                                                     provider:=CultureInfo.CurrentUICulture))
            secondary.Text.Should().Be(expected:=secondaryValue.ToString(format:=If(asMmolL, "0", "0.0"),
                                                                        provider:=CultureInfo.CurrentUICulture))
        Next
    End Sub

    <Fact>
    Public Sub ChartConfiguration_ReusesChartsAndRebuildsForUnitChanges()
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Dim units As New TestNativeUnitsScope()
                Dim previousMaxBasal As Double = MaxBasalPerDose
                Dim previousTreatmentRow As Single = TreatmentInsulinRow
                Dim previousSgRecords As List(Of SG) = SgRecords
                Dim previousColor As KnownColor = GraphColorDictionary(key:="SG Series")
                Try
                    MaxBasalPerDose = 0
                    Using owner As New Form1()
                        Try
                            Dim attachedSeriesCount As Integer = -1
                            Dim attachedLegendCount As Integer = -1
                            AddHandler owner.SplitContainer3.Panel1.ControlAdded,
                                Sub(sender As Object, e As ControlEventArgs)
                                    Dim chart As Chart = TryCast(e.Control, Chart)
                                    If chart IsNot Nothing Then
                                        attachedSeriesCount = chart.Series.Count
                                        attachedLegendCount = chart.Legends.Count
                                    End If
                                End Sub

                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            Dim summary As Chart = owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            Dim active As Chart = owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            Dim treatment As Chart = owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                                             .Single()
                            Dim legend As Legend = owner._summaryChartLegend
                            Dim activeLegend As Legend = owner._activeInsulinChartLegend
                            Dim treatmentLegend As Legend = owner._treatmentMarkersChartLegend
                            Dim series As Series = summary.Series(index:=0)

                            attachedSeriesCount.Should().BeGreaterThan(expected:=0)
                            attachedLegendCount.Should().Be(expected:=1)
                            series.Points.AddXY(xValue:=1, yValue:=2)
                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                 .Single() _
                                                                 .Should() _
                                                                 .BeSameAs(expected:=summary)
                            owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                 .Single() _
                                                                 .Should() _
                                                                 .BeSameAs(expected:=active)
                            owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                 .Single() _
                                                                 .Should() _
                                                                 .BeSameAs(expected:=treatment)
                            owner._summaryChartLegend.Should().BeSameAs(expected:=legend)
                            owner._activeInsulinChartLegend.Should().BeSameAs(expected:=activeLegend)
                            owner._treatmentMarkersChartLegend.Should().BeSameAs(expected:=treatmentLegend)
                            summary.Series(index:=0).Should().BeSameAs(expected:=series)
                            series.Points.Count.Should().Be(expected:=1)

                            Dim area As ChartArea = summary.ChartAreas(name:=NameOf(ChartArea))
                            VerifyGlucoseAxis(area, asMmolL:=False)
                            Dim yMinimum As Double = area.AxisY2.Minimum
                            Dim yMaximum As Double = area.AxisY2.Maximum
                            SgRecords = New List(Of SG) From {
                                New SG With {
                                    .TimestampAsString = "2026-12-01T10:00:00"},
                                New SG With {
                                    .TimestampAsString = "2026-12-02T10:00:00"}}
                            area.AxisX.IntervalOffset = 30
                            area.UpdateChartAreaSgAxisX()
                            Dim oldMinimum As Double = area.AxisX.Minimum
                            Dim oldMaximum As Double = area.AxisX.Maximum
                            area.AxisX.IntervalOffset.Should().Be(expected:=0)
                            SgRecords(index:=0).TimestampAsString = "2026-12-01T10:05:00"
                            SgRecords(index:=1).TimestampAsString = "2026-12-02T10:05:00"
                            area.UpdateChartAreaSgAxisX()
                            area.AxisX.Minimum.Should().BeApproximately(expectedValue:=oldMinimum + (5.0 / 1440),
                                                                        precision:=0.00000001)
                            area.AxisX.Maximum.Should().BeApproximately(expectedValue:=oldMaximum + (5.0 / 1440),
                                                                        precision:=0.00000001)
                            area.AxisY2.Minimum.Should().Be(expected:=yMinimum)
                            area.AxisY2.Maximum.Should().Be(expected:=yMaximum)

                            TestNativeUnitsScope.SetUnits(asMmolL:=True)
                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            Dim updated As Chart = owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            updated.Should().NotBeSameAs(unexpected:=summary)
                            VerifyGlucoseAxis(area:=updated.ChartAreas(name:=NameOf(ChartArea)), asMmolL:=True)

                            Dim changedColor As KnownColor =
                                If(previousColor = KnownColor.Red,
                                   KnownColor.Blue,
                                   KnownColor.Red)
                            GraphColorDictionary(key:="SG Series") = changedColor
                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            Dim recolored As Chart = owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                                          .Single()
                            recolored.Should().NotBeSameAs(unexpected:=updated)
                            recolored.Series(name:=SgSeriesName).Color.ToKnownColor().
                                                                       Should().
                                                                       Be(expected:=changedColor)

                            Dim oldCharts As Chart() = {
                                recolored,
                                owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                     .Single(),
                                owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                        .Single()}
                            Dim oldCallouts As New List(Of Annotation)
                            For Each chart As Chart In oldCharts
                                Dim point As New DataPoint(xValue:=1, yValue:=2)
                                chart.Series(name:=SgSeriesName).Points.Add(item:=point)
                                chart.SetupCallout(currentDataPoint:=point,
                                                   text:="Old patient marker")
                                oldCallouts.Add(item:=chart.Annotations(index:=0))
                                chart.Annotations.Add(item:=
                                    New CalloutAnnotation With {
                                        .Text = "Old patient note"})
                            Next

                            owner.EnsureChartConfiguration(forceRebuild:=True)
                            Dim newCharts As Chart() = {
                                owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                     .Single(),
                                owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                     .Single(),
                                owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                        .Single()}
                            For index As Integer = 0 To newCharts.Length - 1
                                Dim chart As Chart = newCharts(index)
                                chart.Should().NotBeSameAs(unexpected:=oldCharts(index))
                                chart.Annotations.Should().ContainSingle()
                                Dim callout As CalloutAnnotation =
                                    DirectCast(chart.Annotations(index:=0), CalloutAnnotation)
                                callout.Should().NotBeSameAs(unexpected:=oldCallouts(index))
                                callout.Visible.Should().BeFalse()
                                callout.AnchorDataPoint.Should().BeNull()
                                callout.Text.Should().BeNullOrEmpty()

                                Dim dataPoint As New DataPoint(xValue:=3, yValue:=4)
                                chart.Series(name:=SgSeriesName).Points.Add(item:=dataPoint)
                                chart.SetupCallout(currentDataPoint:=dataPoint,
                                                   text:="New patient marker")
                                callout.AnchorDataPoint.Should().BeSameAs(expected:=dataPoint)
                                callout.Text.Should().Be(expected:="New patient marker")
                                callout.Visible.Should().BeTrue()
                                chart.Size = New Size(width:=640, height:=300)
                                Using image As New Bitmap(chart.Width, chart.Height)
                                    chart.DrawToBitmap(bitmap:=image,
                                                       targetBounds:=New Rectangle(location:=Point.Empty, chart.Size))
                                End Using
                            Next
                        Finally
                            For Each chart As Chart In New Chart() {
                                owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                     .SingleOrDefault(),
                                owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                     .SingleOrDefault(),
                                owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                        .SingleOrDefault()}
                                chart?.Annotations.Clear()
                            Next
                        End Try
                    End Using
                Catch ex As Exception
                    failure = ex
                Finally
                    units.Dispose()
                    MaxBasalPerDose = previousMaxBasal
                    TreatmentInsulinRow = previousTreatmentRow
                    SgRecords = previousSgRecords
                    GraphColorDictionary(key:="SG Series") = previousColor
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

    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Sub PlotLimits_CarriesSparseHighAndLowUpdatesIndependently(asMmolL As Boolean)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Dim previousPatient As PatientDataInfo = PatientData
                Dim previousLimits As List(Of Limit) = LimitRecordsList
                Dim previousReadings As List(Of SG) = SgRecords
                Dim previousUser As CurrentUserRecord = CurrentUser
                Try
                    PatientData = New PatientDataInfo With {.BgUnits = "MGDL"}
                    TestNativeUnitsScope.SetUnits(asMmolL)
                    CurrentUser = Nothing
                    LimitRecordsList = New List(Of Limit) From {
                        New Limit With {.TimestampAsString = "2025-04-03T10:28:00", .HighLimit = 260},
                        New Limit With {.TimestampAsString = "2025-04-03T10:27:00", .LowLimit = 75},
                        New Limit With {.TimestampAsString = "2025-04-03T10:25:00", .HighLimit = 250},
                        New Limit With {.TimestampAsString = "2025-04-03T10:20:00", .LowLimit = 80},
                        New Limit With {.TimestampAsString = "2025-04-03T10:10:00", .HighLimit = 200},
                        New Limit With {.TimestampAsString = "2025-04-03T10:05:00", .LowLimit = 70},
                        New Limit With {.TimestampAsString = "2025-04-03T10:00:00"}}
                    PatientData.Limits = LimitRecordsList
                    SgRecords = New List(Of SG) From {
                        New SG With {.TimestampAsString = "2025-04-03T10:00:00"},
                        New SG With {.TimestampAsString = "2025-04-03T10:06:00"},
                        New SG With {.TimestampAsString = "2025-04-03T10:11:00"},
                        New SG With {.TimestampAsString = "2025-04-03T10:21:00"},
                        New SG With {.TimestampAsString = "2025-04-03T10:30:00"}}

                    Using chart As New Chart()
                        chart.Series.Add(name:=HighLimitSeriesName)
                        chart.Series.Add(name:=LowLimitSeriesName)
                        chart.Series.Add(name:=HighTiTRSeriesName)
                        chart.PlotHighLowLimitsAndTargetSg(targetSgOnly:=False)
                        Dim predicate As Func(Of DataPoint, Boolean) =
                            Function(point As DataPoint)
                                Return Not point.IsEmpty
                            End Function
                        Dim highPoints As List(Of DataPoint) =
                            chart.Series(name:=HighLimitSeriesName).Points.Where(predicate).ToList()
                        Dim lowPoints As List(Of DataPoint) =
                            chart.Series(name:=LowLimitSeriesName).Points.Where(predicate).ToList()
                        highPoints.First().XValue.Should().BeApproximately(
                            expectedValue:=SgRecords(index:=2).Timestamp.ToOADate(),
                            precision:=0.00000001)
                        lowPoints.First().XValue.Should().BeApproximately(
                            expectedValue:=SgRecords(index:=1).Timestamp.ToOADate(),
                            precision:=0.00000001)
                        Dim selector As Func(Of DataPoint, Double) =
                            Function(point As DataPoint) As Double
                                Return point.YValues(0)
                            End Function
                        Dim highValues As IEnumerable(Of Double) = highPoints.Select(selector)
                        Dim lowValues As IEnumerable(Of Double) = lowPoints.Select(selector)
                        If asMmolL Then
                            highValues.Select(selector:=AddressOf RoundMmolForComparison).Should().Equal(11.0,
                                                                                                         11.0,
                                                                                                         11.0,
                                                                                                         14.0)
                            lowValues.Select(selector:=AddressOf RoundMmolForComparison).Should().Equal(3.9,
                                                                                                        3.9,
                                                                                                        3.9,
                                                                                                        4.4,
                                                                                                        4.4,
                                                                                                        4.2)
                        Else
                            highValues.Should().Equal(200.0, 200.0, 200.0, 260.0)
                            lowValues.Should().Equal(70.0, 70.0, 70.0, 80.0, 80.0, 75.0)
                        End If
                        LimitRecordsList(index:=0).LowLimit.Should().Be(expected:=0.0F)
                        LimitRecordsList(index:=1).HighLimit.Should().Be(expected:=0.0F)
                    End Using
                Catch ex As Exception
                    failure = ex
                Finally
                    PatientData = previousPatient
                    LimitRecordsList = previousLimits
                    SgRecords = previousReadings
                    CurrentUser = previousUser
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

    <Theory>
    <InlineData(False)>
    <InlineData(True)>
    Public Sub PlotLimits_UsesEachMixedFormatTimestampAndItsDayNightSettings(asMmolL As Boolean)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Dim previousPatient As PatientDataInfo = PatientData
                Dim previousLimits As List(Of Limit) = LimitRecordsList
                Dim previousReadings As List(Of SG) = SgRecords
                Dim previousZone As TimeZoneInfo = PumpTimeZoneInfo
                Dim previousUser As CurrentUserRecord = CurrentUser
                Try
                    PumpTimeZoneInfo = TimeZoneInfo.Utc
                    CurrentUser = Nothing
                    Dim json As String =
                        "{""bgUnits"":""MGDL"",""limits"": [" &
                        "{""timestamp"":""2026-12-24T12:24:55.167-08:00"",""highLimit"":250," &
                        """lowLimit"":75,""isHighDayNightEnabled"":true,""highDayStartsAt"":660," &
                        """highNightStartsAt"":120,""nightHighLimit"":300,""isLowDayNightEnabled"":true," &
                        """lowDayStartsAt"":660,""lowNightStartsAt"":120,""nightLowLimit"":70}," &
                        "{""timestamp"":""2026-12-24T11:00:00"",""highLimit"":240,""lowLimit"":72}," &
                        "{""timestamp"":""2026-12-25T04:00:00"",""highLimit"":0,""lowLimit"":0}]}"
                    Using document As JsonDocument = JsonDocument.Parse(json)
                        PatientData = ParsePatientData(element:=document.RootElement, unknownFields:=Nothing)
                    End Using
                    TestNativeUnitsScope.SetUnits(asMmolL)
                    LimitRecordsList = PatientData.Limits
                    SgRecords = New List(Of SG) From {
                        New SG With {.TimestampAsString = "2026-12-24T10:00:00"},
                        New SG With {.TimestampAsString = "2026-12-24T20:24:55.166Z"},
                        New SG With {.TimestampAsString = "2026-12-24T20:24:55.167Z"},
                        New SG With {.TimestampAsString = "2026-12-25T03:00:00"},
                        New SG With {.TimestampAsString = "2026-12-25T04:00:00"}}

                    Using chart As New Chart()
                        chart.Series.Add(name:=HighLimitSeriesName)
                        chart.Series.Add(name:=LowLimitSeriesName)
                        chart.Series.Add(name:=HighTiTRSeriesName)
                        chart.PlotHighLowLimitsAndTargetSg(targetSgOnly:=False)
                        Dim predicate As Func(Of DataPoint, Boolean) =
                            Function(point As DataPoint)
                                Return Not point.IsEmpty
                            End Function
                        Dim selector As Func(Of DataPoint, Double) =
                            Function(point As DataPoint)
                                Return point.YValues(0)
                            End Function
                        Dim highValues As IEnumerable(Of Double) =
                            chart.Series(name:=HighLimitSeriesName).Points.
                                Where(predicate).
                                Select(selector)
                        Dim lowValues As IEnumerable(Of Double) =
                            chart.Series(name:=LowLimitSeriesName).Points.
                                Where(predicate).
                                Select(selector)
                        If asMmolL Then
                            highValues.Select(selector:=AddressOf RoundMmolForComparison).Should().Equal(
                                13.0, 13.0, 13.0, 14.0, 14.0, 17.0, 17.0, 14.0)
                            lowValues.Select(selector:=AddressOf RoundMmolForComparison).Should().Equal(
                                4.0, 4.0, 4.0, 4.2, 4.2, 3.9, 3.9, 4.2)
                        Else
                            highValues.Should().Equal(240.0, 240.0, 240.0,
                                                      250.0, 250.0, 300.0, 300.0, 250.0)
                            lowValues.Should().Equal(72.0, 72.0, 72.0, 75.0,
                                                     75.0, 70.0, 70.0, 75.0)
                        End If
                        PatientData.Limits(index:=0).HighLimit.Should().Be(expected:=250.0F)
                        PatientData.Limits(index:=0).LowLimit.Should().Be(expected:=75.0F)
                        chart.Series(name:=HighTiTRSeriesName).Points.Count.Should().Be(expected:=5)
                    End Using
                Catch ex As Exception
                    failure = ex
                Finally
                    PatientData = previousPatient
                    LimitRecordsList = previousLimits
                    SgRecords = previousReadings
                    PumpTimeZoneInfo = previousZone
                    CurrentUser = previousUser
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
