import type { ThemeProps } from '@rjsf/core'
import * as T from './templates'
import * as W from './widgets'

/**
 * RJSF theme: every widget, template and button renders AEGOV components
 * (aegov-form-field / label / input / textarea / select / radio(-group) / checkbox(-group) / datepicker /
 * range / fileupload / button / callout), so RJSF never falls back to its default HTML.
 */
export const aegovRjsfTheme: ThemeProps = {
  widgets: {
    TextWidget: W.BaseInputTemplate,
    PasswordWidget: W.BaseInputTemplate,
    EmailWidget: W.BaseInputTemplate,
    URLWidget: W.BaseInputTemplate,
    UpDownWidget: W.BaseInputTemplate,
    ColorWidget: W.BaseInputTemplate,
    HiddenWidget: () => null,
    TextareaWidget: W.TextareaWidget,
    SelectWidget: W.SelectWidget,
    RadioWidget: W.RadioWidget,
    CheckboxWidget: W.CheckboxWidget,
    CheckboxesWidget: W.CheckboxesWidget,
    DateWidget: W.DateWidget,
    AltDateWidget: W.DateWidget,
    DateTimeWidget: W.DateTimeWidget,
    AltDateTimeWidget: W.DateTimeWidget,
    TimeWidget: W.TimeWidget,
    RangeWidget: W.RangeWidget,
    FileWidget: W.FileWidget,
    // AEGOV UAE patterns, selected with "ui:widget"
    emiratesId: W.EmiratesIdWidget,
    contactNumber: W.ContactNumberWidget,
  },
  templates: {
    BaseInputTemplate: W.BaseInputTemplate,
    FieldTemplate: T.FieldTemplate,
    ObjectFieldTemplate: T.ObjectFieldTemplate,
    ArrayFieldTemplate: T.ArrayFieldTemplate,
    ArrayFieldItemTemplate: T.ArrayFieldItemTemplate,
    ArrayFieldItemButtonsTemplate: T.ArrayFieldItemButtonsTemplate,
    ArrayFieldTitleTemplate: T.ArrayFieldTitleTemplate,
    ArrayFieldDescriptionTemplate: T.ArrayFieldDescriptionTemplate,
    ErrorListTemplate: T.ErrorListTemplate,
    FieldErrorTemplate: T.FieldErrorTemplate,
    FieldHelpTemplate: T.FieldHelpTemplate,
    TitleFieldTemplate: T.TitleFieldTemplate,
    DescriptionFieldTemplate: T.DescriptionFieldTemplate,
    UnsupportedFieldTemplate: T.UnsupportedFieldTemplate,
    WrapIfAdditionalTemplate: T.WrapIfAdditionalTemplate,
    MultiSchemaFieldTemplate: T.MultiSchemaFieldTemplate,
    OptionalDataControlsTemplate: T.OptionalDataControlsTemplate,
    ButtonTemplates: {
      SubmitButton: T.SubmitButton,
      AddButton: T.AddButton,
      RemoveButton: T.RemoveButton,
      MoveUpButton: T.MoveUpButton,
      MoveDownButton: T.MoveDownButton,
      CopyButton: T.CopyButton,
      ClearButton: T.ClearButton,
    },
  },
}
