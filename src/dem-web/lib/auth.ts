const AUTH_TOKEN_KEY = "dem.auth.token";
const AUTH_USER_KEY = "dem.auth.user";
const AUTH_EXPIRATION_KEY = "dem.auth.expiration";
const AUTH_MUST_CHANGE_KEY = "dem.auth.mustChangePassword";

export const authEvents = new EventTarget();

export function sessionRoles(): string[] {
  const token = authStorage.getToken();
  if (!token) {
    return [];
  }

  try {
    const segment = token.split(".")[1] ?? "";
    const padded = segment.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(segment.length / 4) * 4, "=");
    const payload = JSON.parse(atob(padded)) as { Roles?: string };
    const parsed = JSON.parse(payload.Roles ?? "[]") as unknown;
    return Array.isArray(parsed) ? parsed.filter((item): item is string => typeof item === "string") : [];
  } catch {
    return [];
  }
}

export function isOperatorOnly(): boolean {
  const roles = sessionRoles().map((role) => role.toUpperCase());
  return roles.includes("OPERATOR") && !roles.includes("ADMINISTRATOR") && !roles.includes("LOCALADMIN");
}

function isAdmin(): boolean {
  return sessionRoles().some((role) => ["ADMINISTRATOR", "LOCALADMIN"].includes(role.toUpperCase()));
}

/** Come online: Operator e Customer hanno solo Home e monitoraggio, senza Configuration. */
export function canConfigure(): boolean {
  return isAdmin();
}

function hasRole(name: string): boolean {
  return sessionRoles().some((role) => role.toUpperCase() === name);
}

/** Il controllo vero è nel server, che limita anche i dati: qui si evita solo di mostrare una voce inutilizzabile. */
export function canReadMonitoring(): boolean {
  return isAdmin() || hasRole("OPERATOR") || hasRole("CUSTOMER");
}

/** Come online: Operator e Customer filtrano solo per attore, senza Company, Plant e Reset. */
export function canFilterByPlant(): boolean {
  return isAdmin();
}

/** Come online: il Customer non ha la colonna Reworks. */
export function canSeeReworks(): boolean {
  return isAdmin() || hasRole("OPERATOR");
}

/** Come online: utenti e regole sono del solo Administrator. */
export function canManageUsers(): boolean {
  return sessionRoles().some((role) => role.toUpperCase() === "ADMINISTRATOR");
}

export type AuthUser = {
  userName?: string;
  businessName?: string;
};

type AuthSession = {
  token: string;
  user?: AuthUser;
  expiration: string;
  remember: boolean;
  mustChangePassword?: boolean;
};

function readStorage(remember: boolean): Storage | null {
  if (typeof window === "undefined") {
    return null;
  }

  return remember ? window.localStorage : window.sessionStorage;
}

function findActiveStorage(): Storage | null {
  if (typeof window === "undefined") {
    return null;
  }

  if (window.sessionStorage.getItem(AUTH_TOKEN_KEY)) {
    return window.sessionStorage;
  }

  if (window.localStorage.getItem(AUTH_TOKEN_KEY)) {
    return window.localStorage;
  }

  return null;
}

function parseExpiration(value: string | null, token: string): Date | null {
  if (value) {
    const parsed = new Date(value);
    if (!Number.isNaN(parsed.getTime())) {
      return parsed;
    }
  }

  try {
    const payload = JSON.parse(atob(token.split(".")[1] ?? "")) as { exp?: number };
    if (typeof payload.exp === "number") {
      return new Date(payload.exp * 1000);
    }
  } catch {
    return null;
  }

  return null;
}

function isExpired(expiration: Date | null): boolean {
  if (expiration === null) {
    return true;
  }

  return expiration.getTime() <= Date.now();
}

export const authStorage = {
  getToken(): string | null {
    const storage = findActiveStorage();
    if (!storage) {
      return null;
    }

    const token = storage.getItem(AUTH_TOKEN_KEY);
    if (!token) {
      return null;
    }

    const expiration = parseExpiration(storage.getItem(AUTH_EXPIRATION_KEY), token);
    if (isExpired(expiration)) {
      authStorage.clearSession();
      return null;
    }

    return token;
  },
  setSession({ token, user, expiration, remember, mustChangePassword }: AuthSession): void {
    if (typeof window === "undefined") {
      return;
    }

    authStorage.clearSession();

    const storage = readStorage(remember);
    if (!storage) {
      return;
    }

    storage.setItem(AUTH_TOKEN_KEY, token);
    storage.setItem(AUTH_EXPIRATION_KEY, expiration);
    if (user?.userName || user?.businessName) {
      storage.setItem(AUTH_USER_KEY, JSON.stringify(user));
    }
    if (mustChangePassword) {
      storage.setItem(AUTH_MUST_CHANGE_KEY, "1");
    }
  },
  mustChangePassword(): boolean {
    return findActiveStorage()?.getItem(AUTH_MUST_CHANGE_KEY) === "1";
  },
  clearMustChangePassword(): void {
    if (typeof window === "undefined") {
      return;
    }

    window.localStorage.removeItem(AUTH_MUST_CHANGE_KEY);
    window.sessionStorage.removeItem(AUTH_MUST_CHANGE_KEY);
  },
  getUser(): AuthUser | null {
    const storage = findActiveStorage();
    if (!storage) {
      return null;
    }

    const raw = storage.getItem(AUTH_USER_KEY);
    if (!raw) {
      return null;
    }

    try {
      return JSON.parse(raw) as AuthUser;
    } catch {
      return null;
    }
  },
  clearSession(): void {
    if (typeof window === "undefined") {
      return;
    }

    window.localStorage.removeItem(AUTH_TOKEN_KEY);
    window.localStorage.removeItem(AUTH_EXPIRATION_KEY);
    window.localStorage.removeItem(AUTH_USER_KEY);
    window.localStorage.removeItem(AUTH_MUST_CHANGE_KEY);
    window.sessionStorage.removeItem(AUTH_TOKEN_KEY);
    window.sessionStorage.removeItem(AUTH_EXPIRATION_KEY);
    window.sessionStorage.removeItem(AUTH_USER_KEY);
    window.sessionStorage.removeItem(AUTH_MUST_CHANGE_KEY);
  },
};

export function notifyUnauthorized(): void {
  authStorage.clearSession();
  authEvents.dispatchEvent(new Event("session-cleared"));
}

export type LoginRequest = {
  userName: string;
  password: string;
  remember: boolean;
};

export type LoginResponse = {
  success: boolean;
  token?: string;
  expiration?: string;
  userName?: string;
  businessName?: string;
  message?: string;
  mustChangePassword?: boolean;
};
