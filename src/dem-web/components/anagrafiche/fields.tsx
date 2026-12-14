"use client";

import { useEffect, type ChangeEvent, type ReactNode, type RefObject } from "react";
import type { Company } from "@/lib/types";

export function bindUserInvalid(form: HTMLFormElement) {
  const sync = (control: EventTarget | null) => {
    if (
      !(control instanceof HTMLInputElement) &&
      !(control instanceof HTMLSelectElement) &&
      !(control instanceof HTMLTextAreaElement)
    ) {
      return;
    }
    if (!control.willValidate) {
      return;
    }
    if (control.matches(":user-invalid")) {
      control.setAttribute("aria-invalid", "true");
    } else {
      control.removeAttribute("aria-invalid");
    }
  };

  const onBlur = (event: FocusEvent) => sync(event.target);
  const onInput = (event: Event) => {
    const target = event.target;
    if (
      (target instanceof HTMLInputElement ||
        target instanceof HTMLSelectElement ||
        target instanceof HTMLTextAreaElement) &&
      target.checkValidity()
    ) {
      target.removeAttribute("aria-invalid");
    }
  };
  const onInvalid = (event: Event) => sync(event.target);

  form.addEventListener("focusout", onBlur);
  form.addEventListener("input", onInput);
  form.addEventListener("invalid", onInvalid, true);

  return () => {
    form.removeEventListener("focusout", onBlur);
    form.removeEventListener("input", onInput);
    form.removeEventListener("invalid", onInvalid, true);
  };
}

export function useUserInvalid(formRef: RefObject<HTMLFormElement | null>, token: string) {
  useEffect(() => {
    const form = formRef.current;
    if (!form) {
      return;
    }
    return bindUserInvalid(form);
  }, [formRef, token]);
}

type FieldProps = {
  id: string;
  name: string;
  label: string;
  required?: boolean;
  readOnly?: boolean;
  defaultValue?: string;
  value?: string;
  onChange?: (value: string) => void;
  type?: "text" | "password" | "number" | "email";
  autoComplete?: string;
  hint?: string;
  error?: string;
  inputMode?: "text" | "numeric" | "email";
  min?: number;
  max?: number;
  maxLength?: number;
};

export function TextField({
  id,
  name,
  label,
  required = false,
  readOnly = false,
  defaultValue = "",
  value,
  onChange,
  type = "text",
  autoComplete = "off",
  hint,
  error,
  inputMode,
  min,
  max,
  maxLength,
}: FieldProps) {
  const hintId = hint ? `${id}-hint` : undefined;
  const errorId = `${id}-error`;
  const describedBy = [hintId, errorId].filter(Boolean).join(" ") || undefined;

  return (
    <div className="field">
      <label htmlFor={id}>
        {label}
        {required ? (
          <span aria-hidden="true"> *</span>
        ) : null}
      </label>
      {hint ? (
        <p id={hintId} className="field-hint">
          {hint}
        </p>
      ) : null}
      <input
        id={id}
        name={name}
        type={type}
        required={required}
        readOnly={readOnly}
        {...(value === undefined ? { defaultValue } : { value, onChange: (event: ChangeEvent<HTMLInputElement>) => onChange?.(event.target.value) })}
        autoComplete={autoComplete}
        inputMode={inputMode}
        min={min}
        max={max}
        maxLength={maxLength}
        aria-invalid={error ? true : undefined}
        aria-errormessage={errorId}
        aria-describedby={describedBy}
      />
      <p id={errorId} className="field-error">
        <span aria-hidden="true">!</span> {error ?? "Campo obbligatorio."}
      </p>
    </div>
  );
}

export function SelectField({
  id,
  name,
  label,
  required = false,
  defaultValue = "",
  error,
  children,
}: {
  id: string;
  name: string;
  label: string;
  required?: boolean;
  defaultValue?: string;
  error?: string;
  children: ReactNode;
}) {
  const errorId = `${id}-error`;
  return (
    <div className="field">
      <label htmlFor={id}>
        {label}
        {required ? <span aria-hidden="true"> *</span> : null}
      </label>
      <select
        id={id}
        name={name}
        required={required}
        defaultValue={defaultValue}
        aria-invalid={error ? true : undefined}
        aria-errormessage={errorId}
      >
        {children}
      </select>
      <p id={errorId} className="field-error">
        <span aria-hidden="true">!</span> {error ?? "Campo obbligatorio."}
      </p>
    </div>
  );
}

export function CheckField({
  id,
  name,
  label,
  defaultChecked,
  checked,
  onChange,
}: {
  id: string;
  name: string;
  label: string;
  defaultChecked?: boolean;
  checked?: boolean;
  onChange?: (checked: boolean) => void;
}) {
  return (
    <div className="field check-field">
      <input
        id={id}
        name={name}
        type="checkbox"
        {...(checked === undefined
          ? { defaultChecked }
          : { checked, onChange: (event: ChangeEvent<HTMLInputElement>) => onChange?.(event.target.checked) })}
      />
      <label htmlFor={id}>{label}</label>
    </div>
  );
}

export function presence(value: boolean) {
  return value ? "Presente" : "Assente";
}

export function SearchField({
  id,
  label,
  value,
  onChange,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
}) {
  return (
    <div className="list-tools">
      <div className="field field-search">
        <label htmlFor={id}>{label}</label>
        <input
          id={id}
          type="search"
          value={value}
          autoComplete="off"
          onChange={(event) => onChange(event.target.value)}
        />
      </div>
      <div className="filter-slot" data-filter-slot="" />
    </div>
  );
}

export function matchesQuery(query: string, parts: Array<string | null | undefined>) {
  const needle = query.trim().toLocaleLowerCase();
  if (!needle) {
    return true;
  }
  return parts.some((part) => (part ?? "").toLocaleLowerCase().includes(needle));
}

export function selectableCompanies(companies: Company[], current: string) {
  return companies.filter((company) => company.active || company.code === current);
}
