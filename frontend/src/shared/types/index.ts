export * from '../api/types';
import type { components } from "../api/schema";

export type UserRole = "USER" | "ORGANIZER" | "ADMIN";

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
}

export interface AuthResponse {
  accessToken: string;
  expiresIn: number;
  user: UserProfile;
}

export type EventBrief = components["schemas"]["EventBriefDto"];
