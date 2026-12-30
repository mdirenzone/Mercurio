import type { Metadata } from "next";
import { ProfileLoader } from "@/components/json/profile-loader";

export const metadata: Metadata = { title: "Profilo JSON" };

const number = (value: string | string[] | undefined) => (typeof value === "string" && /^\d+$/.test(value) ? Number(value) : null);

export default async function JsonProfilePage({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const query = await searchParams;
  const direction = number(query.direzione);
  const id = number(query.id);
  const schema = number(query.schema);
  return <ProfileLoader key={`${id}-${schema}-${direction}`} id={id} schemaId={schema} direction={direction === 1 || direction === 2 ? direction : null} />;
}
