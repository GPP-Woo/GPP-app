export const PublicatieStatus = Object.freeze({
  concept: "concept",
  gepubliceerd: "gepubliceerd",
  ingetrokken: "ingetrokken"
});

type PublicatieStatus = keyof typeof PublicatieStatus;

type PendingDocumentAction = "delete" | "retract" | null;

export const PendingDocumentActions: Record<PublicatieStatus, PendingDocumentAction> =
  Object.freeze({
    concept: "delete",
    gepubliceerd: "retract",
    ingetrokken: null
  });

export const Archiefnominatie = Object.freeze({
  blijvend_bewaren: "overbrengen",
  vernietigen: "vernietigen"
});

export const BeschikbaarRechtsmiddel = Object.freeze({
  zienswijze: "zienswijze",
  bezwaar: "bezwaar",
  anders_geen: "anders_geen"
});

export type Publicatie = {
  uuid?: string;
  publisher: string | null;
  verantwoordelijke: string | null;
  officieleTitel: string;
  verkorteTitel: string;
  omschrijving: string;
  eigenaar?: Eigenaar;
  eigenaarGroep: EigenaarGroep | null;
  publicatiestatus: PublicatieStatus;
  registratiedatum?: string;
  gepubliceerdOp?: string;
  datumBeginGeldigheid?: string | null;
  datumEindeGeldigheid?: string | null;
  informatieCategorieen: string[];
  onderwerpen: string[];
  kenmerken: Kenmerk[];
  urlPublicatieExtern?: string;
  bronBewaartermijn?: string;
  selectiecategorie?: string;
  archiefnominatie?: keyof typeof Archiefnominatie | "";
  archiefactiedatum?: string | null;
  toelichtingBewaartermijn?: string;
};

export type InzageProcedure = {
  uuid?: string;
  publicatie: string;
  urlBekendmaking?: string;
  toelichting: string;
  beschikbaarRechtsmiddel: keyof typeof BeschikbaarRechtsmiddel | "";
  urlReactieformulier?: string;
  datumBeginInzagetermijn: string;
  datumEindeInzagetermijn: string;
  automatischIntrekken: boolean;
  pendingAction?: "delete" | null;
};

export type PublicatieDocument = {
  uuid?: string;
  publicatie: string;
  officieleTitel: string;
  verkorteTitel?: string;
  omschrijving?: string;
  publicatiestatus: PublicatieStatus;
  pendingAction?: PendingDocumentAction;
  creatiedatum: string;
  ontvangstdatum?: string | null;
  datumOndertekend?: string | null;
  bestandsnaam: string;
  bestandsformaat: string;
  bestandsomvang: number;
  bestandsdelen?: Bestandsdeel[] | null;
  kenmerken: Kenmerk[];
  uploadVoltooid?: boolean;
  _client?: ClientState;
};

// client-only state, never sent to the API
export type ClientState = {
  file?: File;
  upload?: UploadState;
  error?: string;
};

export const UploadStatus = Object.freeze({
  pending: "pending",
  uploading: "uploading",
  done: "done",
  failed: "failed"
});

export type UploadStatus = keyof typeof UploadStatus;

export type UploadState = {
  progress: number;
  status: UploadStatus;
};

export type Onderwerp = {
  uuid: string;
  publicaties: string[];
  officieleTitel: string;
  omschrijving: string;
  publicatiestatus: PublicatieStatus;
  promoot: boolean;
  registratiedatum: string;
};

export type Eigenaar = {
  identifier: string;
  weergaveNaam: string;
};

type EigenaarGroep = {
  identifier: string;
  weergaveNaam: string;
};

export type Bestandsdeel = {
  url: string;
  volgnummer: number;
  omvang: number;
};

export type MimeType = {
  identifier: string;
  name: string;
  mimeType: string;
  extension?: string;
};

export type MijnGebruikersgroep = {
  uuid: string;
  naam: string;
  isGeautoriseerdVoorInzageProcedure: boolean;
  gekoppeldeWaardelijsten: string[];
};

export type Kenmerk = {
  kenmerk: string;
  bron: string;
};

export type WaardelijstItem = {
  uuid: string;
  naam: string;
};
