import type { Metadata } from "next";
import { ProfilesScreen } from "@/components/json/profiles-screen";

export const metadata: Metadata = { title: "Profili JSON" };

export default function JsonProfilesPage() {
  return <ProfilesScreen />;
}
