import type { Metadata } from "next";
import { AssociationsScreen } from "@/components/anagrafiche/associations-screen";

export const metadata: Metadata = { title: "Attori e stabilimenti" };

export default function AssociationsPage() {
  return (
    <>
      <style>{`.association-actors,
.association-actors .table-wrap {
  -ms-overflow-style: none;
  scrollbar-width: none;
}
.association-actors::-webkit-scrollbar,
.association-actors .table-wrap::-webkit-scrollbar {
  display: none;
}`}</style>
      <AssociationsScreen />
    </>
  );
}
