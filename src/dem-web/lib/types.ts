export type Company = {
  code: string;
  description: string;
  active: boolean;
};

export type DocumentType = Company;

export type Actor = {
  companyCode: string;
  code: string;
  description: string;
  active: boolean;
};

export type Mailbox = {
  address: string | null;
  server: string | null;
  port: number | null;
  user: string | null;
};

export type MailboxInput = {
  address: string | null;
  server: string | null;
  port: number | null;
  user: string | null;
  password: string | null;
};

export type PlantListItem = {
  companyCode: string;
  code: string;
  masterPlantCode: string | null;
  description: string;
  active: boolean;
  inboundMail: Mailbox | null;
  outboundMail: Mailbox | null;
  hasInboundPassword: boolean;
  hasOutboundPassword: boolean;
  hasConnection: boolean;
  localQueuePath: string | null;
};

export type PlantDetail = {
  companyCode: string;
  code: string;
  masterPlantCode: string | null;
  description: string;
  active: boolean;
  inboundMail: Mailbox | null;
  outboundMail: Mailbox | null;
  hasInboundPassword: boolean;
  hasOutboundPassword: boolean;
  hasConnection: boolean;
  localQueuePath: string | null;
};

export type ActorPlantLink = {
  plantCode: string;
  description: string;
  assigned: boolean;
  active: boolean;
};

export type ActorPlantIndexItem = {
  actorCode: string;
  companyCode: string;
  description: string;
  active: boolean;
  plantCodes: string[];
};

export type PlantConnectionProbe = {
  reachable: boolean;
  message: string;
};

export type ActorPlantOverview = {
  actorCode: string;
  plants: ActorPlantLink[];
};
