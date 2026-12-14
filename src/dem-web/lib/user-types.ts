export type UserListItem = {
  id: number;
  userId: string;
  username: string;
  email: string | null;
  passwordNeverExpires: boolean;
  active: boolean;
  awaitingFirstLogin: boolean;
  ruleIds: number[];
  ruleTitles: string[];
};

export type RuleListItem = {
  id: number;
  key: string;
  title: string;
  description: string;
};

export type UserRuleChoice = RuleListItem & {
  assigned: boolean;
};

export type UserRules = {
  id: number;
  userId: string;
  username: string;
  email: string | null;
  active: boolean;
  rules: UserRuleChoice[];
};

export type UserPlantLink = {
  id: number;
  code: string;
  description: string;
  assigned: boolean;
};

export type UserPlants = {
  id: number;
  plants: UserPlantLink[];
};

export type UserActorLink = {
  id: number;
  code: string;
  description: string;
  active: boolean;
  assigned: boolean;
  plantIds: number[];
};

export type UserActors = {
  id: number;
  actors: UserActorLink[];
};

export type UserFlowLink = {
  id: number;
  active: boolean;
  delivery: string;
  plant: string;
  documentType: string;
  description: string;
  assigned: boolean;
  plantId: number | null;
};

export type UserFlows = {
  id: number;
  flows: UserFlowLink[];
};

export type UserActorPlantLink = {
  id: number;
  plantId: number;
  plantCode: string;
  plant: string;
  actorCode: string;
  description: string;
  assigned: boolean;
};

export type UserActorPlants = {
  id: number;
  actorPlants: UserActorPlantLink[];
};

export function userStatus(user: Pick<UserListItem, "active" | "awaitingFirstLogin">) {
  if (!user.active) {
    return "Non attivo";
  }
  if (user.awaitingFirstLogin) {
    return "In attesa del primo accesso";
  }
  return "Normale";
}
