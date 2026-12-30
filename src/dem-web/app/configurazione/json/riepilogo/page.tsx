import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { OnlineSummary } from "@/components/json/online-summary";

export const metadata: Metadata = { title: "Da riportare nella console online" };

export default async function OnlineSummaryPage({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const { id } = await searchParams;
  if (typeof id !== "string" || !/^\d+$/.test(id)) {
    redirect("/configurazione/json");
  }
  return <OnlineSummary id={Number(id)} />;
}
