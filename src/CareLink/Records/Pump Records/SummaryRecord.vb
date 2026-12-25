' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.ComponentModel.DataAnnotations.Schema
Imports System.Text.Json.Serialization

''' <summary>
'''   Represents a summary record for pump data, containing a record
'''   number, key, value, and message.
'''   Provides multiple constructors for different initialization scenarios and
'''   implements <see cref="IComparable"/> for sorting.
''' </summary>
Public Class SummaryRecord
    Implements IComparable

    ''' <summary>
    '''  Initializes a new instance of the <see cref="SummaryRecord"/> class
    '''  using a key-value pair
    '''  and a message lookup table. Used where the message needs to be translated.
    ''' </summary>
    ''' <param name="recordNumber">
    '''  The record number associated with this summary record.
    ''' </param>
    ''' <param name="kvp">A key-value pair representing the data row.</param>
    ''' <param name="messages">A dictionary containing message translations.</param>
    ''' <param name="messageTableName">
    '''  The name of the message table for error reporting.
    ''' </param>
    ''' <remarks>Handles messages that are not in the message table.</remarks>
    Protected Friend Sub New(recordNumber As Single,
                             kvp As KeyValuePair(Of String, String),
                             messages As Dictionary(Of String, String),
                             messageTableName As String)

        Me.New(recordNumber, kvp)
        Dim message As String = ""
        If Not String.IsNullOrWhiteSpace(kvp.Value) Then
            If Not messages.TryGetValue(key:=kvp.Value, value:=message) Then
                Select Case kvp.Value
                    Case "SG_ABOVE_400_MGDL"
                        message = $"SG Above{vbCrLf}{GetTirHighLimitWithUnits()}"

                    Case "SG_BELOW_50_MGDL"
                        Dim lowLimit As String =
                            If(NativeMmolL,
                               MmolL2_8Min.ToString(format:="F1"),
                               MmDl50Min.ToString(format:="F0"))
                        lowLimit = lowLimit.Replace(oldValue:=CareLinkDecimalSeparator, newValue:=DecimalSeparator)
                        message = $"SG Below{vbCrLf}{lowLimit}"

                    Case "SG_BELOW_40_MGDL"
                        Dim lowLimit As String =
                            If(NativeMmolL,
                               MmolL2_2UrgentLow.ToString(format:="F1"),
                               MmDl40UrgentLow.ToString(format:="F0"))
                        lowLimit = lowLimit.Replace(oldValue:=CareLinkDecimalSeparator, newValue:=DecimalSeparator)
                        message = $"SG Below{vbCrLf}{lowLimit}"
                    Case "WARM_UP"
                        Dim timeRemaining As String
                        message = "Warm Up..."
                        If SystemStatusTimeRemaining.TotalMilliseconds > 0 Then
                            timeRemaining = SystemStatusTimeRemaining.ToFormattedTimeSpan(unit:="hr")
                            message = $"{message.Remove(s:="...")} time remaining {vbCrLf}{timeRemaining}"
                        End If

                    Case "NA", "N/A"
                        message = "N/A"

                    Case Else
                        If s_showLogger Then
                            Debugger.Break()
                            Dim stackFrame As New StackFrame(skipFrames:=0, needFileInfo:=True)
                            MsgBox(heading:=$"{kvp.Value} is unknown message for {messageTableName}!",
                                   prompt:="",
                                   buttonStyle:=MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation,
                                   title:=GetTitleFromStack(stackFrame))
                        End If
                        message = kvp.Value.ToTitle
                End Select
            End If
        End If
        Me.Message = message.Replace(oldValue:=vbCrLf, newValue:=" ")
    End Sub

    ''' <summary>
    '''  Initializes a new instance of the <see cref="SummaryRecord"/> class
    '''  from a key-value pair
    '''  and an optional message.
    ''' </summary>
    ''' <param name="recordNumber">
    '''  The record number associated with this summary record.
    ''' </param>
    ''' <param name="kvp">A key-value pair representing the data row.</param>
    ''' <param name="message">An optional message for the record.</param>
    Protected Friend Sub New(
            recordNumber As Single,
            kvp As KeyValuePair(Of String, String),
            Optional message As String = "")

        Me.New(recordNumber, kvp.Key, kvp.Value, message)
    End Sub

    ''' <summary>
    '''  Initializes a new instance of the <see cref="SummaryRecord"/> class
    '''  using a <see cref="ServerDataEnum"/> key and value.
    ''' </summary>
    ''' <param name="recordNumber">
    '''  The record number associated with this summary record.
    ''' </param>
    ''' <param name="key">The key as a <see cref="ServerDataEnum"/> enum value.</param>
    ''' <param name="value">The value associated with the key.</param>
    Protected Friend Sub New(recordNumber As Single, key As ServerDataEnum, value As String)
        Me.New(recordNumber, key:=key.ToString, value, message:="")
    End Sub

    ''' <summary>
    '''  Initializes a new instance of the <see cref="SummaryRecord"/>
    '''  class using a key and a default message.
    '''  Used where we will provide a Button to click for details on another
    '''  <see cref="TabPage"/>.
    ''' </summary>
    ''' <param name="recordNumber">
    '''  The record number associated with this summary record.
    ''' </param>
    ''' <param name="key">The key for the record.</param>
    ''' <remarks>
    '''  Used where we will provide a Button to click for details
    '''  on another <see cref="TabPage"/>.
    ''' </remarks>
    Protected Friend Sub New(recordNumber As Single, key As String)
        Me.New(recordNumber, key, value:=ClickToShowDetails, message:="")
    End Sub

    ''' <summary>
    ''' Initializes a new instance of the <see cref="SummaryRecord"/> class
    ''' using a record number, key, value, and message.
    ''' </summary>
    ''' <param name="recordNumber">
    '''  The record number associated with this summary record.
    ''' </param>
    ''' <param name="key">The key for the record.</param>
    ''' <param name="value">The value associated with the key.</param>
    ''' <param name="message">The message for the record.</param>
    Protected Friend Sub New(recordNumber As Single,
                             key As String,
                             value As String,
                             message As String)

        Me.RecordNumber = recordNumber + 1
        Me.Key = key
        Dim result As Boolean
        Me.Value = If(Boolean.TryParse(value, result),
                      value.ToTitleCase,
                      value)

        Me.Message = message
    End Sub

    <JsonIgnore>
    <DisplayName("Record Number")>
    <Column(Order:=0, TypeName:=NameOf(RecordNumber))>
    Public ReadOnly Property RecordNumber As Single

    <DisplayName("Key")>
    <Column(Order:=1, TypeName:=NameOf([String]))>
    Public ReadOnly Property Key As String

    <DisplayName("Value")>
    <Column(Order:=2, TypeName:=NameOf([String]))>
    Public ReadOnly Property Value As String

    <DisplayName("Message")>
    <Column(Order:=3, TypeName:=NameOf([String]))>
    Public ReadOnly Property Message As String = ""

    ''' <summary>
    '''  Compares this instance with a specified <see cref="SummaryRecord"/> and
    '''  indicates whether this instance
    '''  precedes, follows, or appears in the same position in the sort order
    '''  as the specified object.
    ''' </summary>
    ''' <param name="obj">The object to compare with this instance.</param>
    ''' <returns>
    '''  A value that indicates the relative order of the objects being compared.
    ''' </returns>
    ''' <exception cref="ArgumentException">
    '''  Thrown when the object is not a <see cref="SummaryRecord"/>.
    ''' </exception>
    Public Function CompareTo(obj As Object) As Integer Implements IComparable.CompareTo
        Dim bom As SummaryRecord = CType(obj, SummaryRecord)

        If bom IsNot Nothing Then
            Return Me.RecordNumber.CompareTo(bom.RecordNumber)
        Else
            Throw New ArgumentException("Object is not a BomItem")
        End If
    End Function

End Class
