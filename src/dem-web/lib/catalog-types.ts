export type LookupItem = { id: number; label: string; hidden?: boolean };
export type DateFormatItem = { id: number; label: string; pattern: string | null; sample: string | null };
export type PartyItem = { id: number; companyId: number | null; code: string; label: string };

export type CatalogLookups = {
  docFormats: LookupItem[];
  separators: LookupItem[];
  fieldSeparators: LookupItem[];
  dateFormats: DateFormatItem[];
  fieldTypes: LookupItem[];
  recordTypes: LookupItem[];
  flowTypes: LookupItem[];
  deliveryTypes: LookupItem[];
  transferTypes: LookupItem[];
  excelTemplates: LookupItem[];
  errorTypes: LookupItem[];
  fileAppendModes: LookupItem[];
  fileEncodings: LookupItem[];
  scheduleTypes: LookupItem[];
  subdayTypes: LookupItem[];
  monthlyDayCodes: LookupItem[];
  companies: PartyItem[];
  plants: PartyItem[];
  actors: PartyItem[];
  docTypes: PartyItem[];
  testSteps: LookupItem[];
};

export type SchemaField = {
  id: number | null;
  position: number;
  sourceName: string | null;
  name: string | null;
  typeId: number | null;
  posStart: number | null;
  length: number | null;
  required: boolean;
  skip: boolean;
  trim: boolean;
  isKey: boolean;
  isRecordTypeIdentifier: boolean;
  align: string | null;
  minusPosition: string | null;
  thousandSeparatorId: number | null;
  decimalSeparatorId: number | null;
  decimals: number | null;
  factor: number | null;
  dateFormatId: number | null;
  fixedValue: string | null;
  filler: string | null;
  note: string | null;
};

export type SchemaDetail = {
  id: number;
  description: string | null;
  docFormatId: number | null;
  docFormat: string | null;
  csvTerminator: boolean;
  separatorId: number | null;
  separator: string | null;
  hasHeader: boolean;
  recordTypeIdentifier: string | null;
  excelTemplateId: number | null;
  excelTemplate: string | null;
  note: string | null;
  fields: number;
  lastUpdate: string | null;
  active: boolean;
  fieldRows: SchemaField[] | null;
  headerFieldRows: SchemaField[] | null;
};

export function emptyField(position: number, typeId: number): SchemaField {
  return {
    id: null,
    position,
    sourceName: "",
    name: "",
    typeId,
    posStart: null,
    length: null,
    required: false,
    skip: false,
    trim: typeId !== 3,
    isKey: false,
    isRecordTypeIdentifier: false,
    align: null,
    minusPosition: null,
    thousandSeparatorId: null,
    decimalSeparatorId: null,
    decimals: typeId === 1 ? 0 : null,
    factor: null,
    dateFormatId: null,
    fixedValue: null,
    filler: null,
    note: null,
  };
}
