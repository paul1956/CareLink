' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class DeviceModelMapTests

    <Theory>
    <InlineData("MMT-8162", True, "MMT-1884")>
    <InlineData("MMT-1884", False, "MMT-8162")>
    Public Sub IsFlex_CachesBothResultsUntilReset(model As String, expected As Boolean, nextModel As String)
        Try
            Using patient As New TestPatientScope(modelNumber:=model)
                IsFlexFitReset()
                IsFlexFit().Should().Be(expected)

                PatientData.MedicalDeviceInformation.ModelNumber = nextModel
                IsFlexFit().Should().Be(expected)

                IsFlexFitReset()
                IsFlexFit().Should().Be(expected:=Not expected)
            End Using
        Finally
            IsFlexFitReset()
        End Try
    End Sub

    <Fact>
    Public Sub IsFlex_DoesNotCacheWhenPatientDataIsUnavailable()
        Dim previousPatient As PatientDataInfo = PatientData
        Try
            PatientData = Nothing
            IsFlexFitReset()
            IsFlexFit().Should().BeFalse()

            PatientData = New PatientDataInfo With {
                .MedicalDeviceInformation = New MedicalDeviceInformation With {.ModelNumber = "MMT-8162"}}
            IsFlexFit().Should().BeTrue()
        Finally
            PatientData = previousPatient
            IsFlexFitReset()
        End Try
    End Sub

End Class
