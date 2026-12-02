' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink

Friend NotInheritable Class TestPatientScope
    Implements IDisposable

    Private ReadOnly _previousPatient As PatientDataInfo

    Public Sub New(modelNumber As String)
        _previousPatient = PatientData
        PatientData = New PatientDataInfo With {
            .MedicalDeviceInformation = New MedicalDeviceInformation With {.ModelNumber = modelNumber}}
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        PatientData = _previousPatient
    End Sub

End Class
