' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json
Imports System.Text.Json.Serialization
Imports System.Text.Json.Serialization.Metadata

Friend Module PatientDataJson

    Private ReadOnly s_patientOptions As New JsonSerializerOptions(options:=DeserializationOptions) With {
        .UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        .TypeInfoResolver = New DefaultJsonTypeInfoResolver()}

    Private Sub FindUnknownFields(element As JsonElement,
                                  typeInfo As JsonTypeInfo,
                                  path As String,
                                  fields As ISet(Of String))
        If element.ValueKind = JsonValueKind.Null Then
            Return
        End If

        Select Case typeInfo.Kind
            Case JsonTypeInfoKind.Object
                If element.ValueKind <> JsonValueKind.Object Then Return
                For Each item As JsonProperty In element.EnumerateObject()
                    Dim predicate As Func(Of JsonPropertyInfo, Boolean) =
                        Function(p As JsonPropertyInfo)
                            Return Not p.IsExtensionData AndAlso
                                String.Equals(a:=p.Name, b:=item.Name, ComparisonType)
                        End Function
                    Dim info As JsonPropertyInfo =
                        typeInfo.Properties.FirstOrDefault(predicate)

                    Dim childPath As String = $"{path}.{item.Name}"
                    If info Is Nothing Then
                        fields.Add(item:=childPath)
                    Else
                        FindUnknownFields(element:=item.Value,
                                          typeInfo:=s_patientOptions.GetTypeInfo(type:=info.PropertyType),
                                          path:=childPath,
                                          fields)
                    End If
                Next
            Case JsonTypeInfoKind.Enumerable
                If element.ValueKind <> JsonValueKind.Array Then
                    Return
                End If
                Dim elementType As Type = If(typeInfo.Type.IsArray,
                                             typeInfo.Type.GetElementType(),
                                             typeInfo.Type.GetGenericArguments().FirstOrDefault())
                If elementType Is Nothing Then Return
                Dim itemInfo As JsonTypeInfo = s_patientOptions.GetTypeInfo(type:=elementType)
                For Each item As JsonElement In element.EnumerateArray()
                    FindUnknownFields(element:=item,
                                      typeInfo:=itemInfo,
                                      path:=$"{path}[]",
                                      fields)
                Next
            Case JsonTypeInfoKind.Dictionary
                If element.ValueKind <> JsonValueKind.Object Then Return
                Dim arguments As Type() = typeInfo.Type.GetGenericArguments()
                If arguments.Length <> 2 Then Return
                Dim valueInfo As JsonTypeInfo = s_patientOptions.GetTypeInfo(type:=arguments(1))
                For Each item As JsonProperty In element.EnumerateObject()
                    FindUnknownFields(element:=item.Value,
                                      typeInfo:=valueInfo,
                                      path:=$"{path}.*",
                                      fields)
                Next
        End Select
    End Sub

    Friend Function ParsePatientData(element As JsonElement, unknownFields As ISet(Of String)) As PatientDataInfo
        If element.ValueKind <> JsonValueKind.Object Then
            Throw New JsonException(message:="Patient data must be a JSON object.")
        End If

        Dim typeInfo As JsonTypeInfo = s_patientOptions.GetTypeInfo(Of PatientDataInfo)()
        Dim predicate As Func(Of JsonProperty, Boolean) =
            Function(p As JsonProperty)
                Dim predicate1 As Func(Of JsonPropertyInfo, Boolean) =
                Function(info As JsonPropertyInfo)
                    Return String.Equals(a:=p.Name, b:=info.Name, ComparisonType)
                End Function
                Return typeInfo.Properties.Any(predicate:=predicate1)
            End Function
        Dim hasKnownField As Boolean = element.EnumerateObject().Any(predicate)
        If Not hasKnownField Then
            Throw New JsonException(message:="The file does not contain recognizable patient data.")
        End If

        Dim result As PatientDataInfo =
            JsonSerializer.Deserialize(Of PatientDataInfo)(element, options:=s_patientOptions)
        If unknownFields IsNot Nothing Then
            FindUnknownFields(element,
                              typeInfo,
                              path:="$",
                              fields:=unknownFields)
        End If

        Return result
    End Function

End Module
