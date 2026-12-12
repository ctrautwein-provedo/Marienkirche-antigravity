export const APP_ROLES = [
  "Admin",
  "GottesdienstPlaner",
  "Kirchenvorstand",
  "Mitarbeiter",
  "Benutzer",
] as const;

export type AppRole = (typeof APP_ROLES)[number];

export type ApprovalStatus = "Approved" | "Pending" | "Rejected";

export interface RegistrationInterestOption {
  key: string;
  label: string;
}

export const REGISTRATION_INTERESTS: readonly RegistrationInterestOption[] = [
  { key: "gemeindemitglied", label: "Gemeindemitglied" },
  { key: "gemeindeleben", label: "Ich interessiere mich für das Gemeindeleben" },
  { key: "musik", label: "Ich möchte Musik machen" },
  { key: "kinder-jugend", label: "Ich interessiere mich für die Kinder- und Jugendarbeit" },
  { key: "jg", label: "Ich möchte in der JG mitmachen" },
];

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  phoneNumber?: string | null;
  phoneVisibleToMembers: boolean;
  bio?: string | null;
  receiveTicketCommentEmails: boolean;
  isActive: boolean;
  approvalStatus: ApprovalStatus;
  registrationInterests: string[];
  registrationNote?: string | null;
  approvedAt?: string | null;
  approvedByUserId?: string | null;
  roles: AppRole[];
  createdAt: string;
}

export interface CurrentUserContext {
  userId: string;
  email: string;
  displayName: string;
  roles: AppRole[];
  isAdmin: boolean;
  canPlanWorship: boolean;
  canAccessKirchenvorstand: boolean;
  isMitarbeiter: boolean;
  canApproveRegistrations: boolean;
}

export type GroupCategory =
  | "Musik"
  | "Ausschuss"
  | "Jugend"
  | "Gemeindeleben"
  | "Seelsorge";

export type GroupJoinMode = "Open" | "RequestToJoin" | "InviteOnly";
export type GroupMemberRole = "Member" | "Leader";
export type MembershipStatus = "Active" | "Pending";

export interface ParishGroup {
  id: number;
  name: string;
  description: string;
  category: GroupCategory;
  joinMode: GroupJoinMode;
  regularScheduleText?: string | null;
  meetingPlace?: string | null;
  createdAt: string;
}

export interface GroupMembership {
  id: number;
  groupId: number;
  userId: string;
  userDisplayName?: string;
  userEmail?: string;
  role: GroupMemberRole;
  status: MembershipStatus;
  joinedAt: string;
}

export interface ParishGroupWithMembers extends ParishGroup {
  memberships: GroupMembership[];
}

export type ServiceRoleType =
  | "Pfarrperson"
  | "Kirchner"
  | "Lektor"
  | "Musik"
  | "Technik"
  | "Kirchenkaffee"
  | "Kindergottesdienst"
  | "Sonstiges";

export type AssignmentStatus = "Open" | "Assigned" | "Confirmed" | "Declined";

export interface ServiceAssignment {
  id: number;
  worshipServiceId: number;
  roleType: ServiceRoleType;
  customRoleTitle?: string | null;
  assignedUserId?: string | null;
  assignedUserDisplayName?: string | null;
  assignedGroupId?: number | null;
  assignedGroupName?: string | null;
  allowSelfSignup: boolean;
  status: AssignmentStatus;
  notes?: string | null;
}

export interface WorshipService {
  id: number;
  title: string;
  liturgicalDay?: string | null;
  startLocal: string; // YYYY-MM-DDTHH:mm:ss
  endLocal: string;
  location: string;
  hasCommunion: boolean;
  hasBaptism: boolean;
  isFamilyService: boolean;
  hasChurchCoffee: boolean;
  specialFeatures?: string | null;
  offeringPurpose?: string | null;
  internalNotes?: string | null;
  assignments: ServiceAssignment[];
}

export type EventCategory = "Gemeinde" | "Gruppe" | "Konzert" | "Sitzung" | "Freizeit";
export type RecurrencePattern =
  | "None"
  | "Weekly"
  | "BiWeekly"
  | "MonthlyDate"
  | "MonthlyNthWeekday";
export type RsvpStatus = "Attending" | "Maybe" | "Declined";

export interface EventRsvp {
  id: number;
  calendarEventId: number;
  occurrenceDate: string; // YYYY-MM-DD
  userId: string;
  userDisplayName?: string;
  status: RsvpStatus;
}

export interface CalendarEvent {
  id: number;
  title: string;
  description?: string | null;
  location?: string | null;
  startLocal: string;
  endLocal: string;
  allDay: boolean;
  category: EventCategory;
  groupId?: number | null;
  groupName?: string | null;
  isPublicToParish: boolean;
  recurrencePattern: RecurrencePattern;
  recurrenceUntil?: string | null; // YYYY-MM-DD
  cancelledDates: string[]; // YYYY-MM-DD[]
  createdByUserId?: string | null;
  rsvps?: EventRsvp[];
}

export interface CalendarOccurrence {
  sourceKey: string;
  calendarEventId: number | null;
  worshipServiceId: number | null;
  groupId: number | null;
  groupName: string | null;
  title: string;
  description: string | null;
  location: string | null;
  startLocal: string;
  endLocal: string;
  allDay: boolean;
  isWorshipService: boolean;
  isRecurring: boolean;
  categoryLabel: string;
  badges: string[];
  musicSummary: string | null;
  pastorSummary: string | null;
  occurrenceDate: string; // YYYY-MM-DD
}

export interface WikiRevision {
  id: number;
  wikiPageId: number;
  markdownContent: string;
  summary?: string | null;
  editedAt: string;
  editedByUserId?: string | null;
  editedByDisplayName?: string | null;
}

export interface WikiBuffetItem {
  id: number;
  wikiPageId: number;
  itemName: string;
  neededCount: number;
  claimedByUserId?: string | null;
  claimedByDisplayName?: string | null;
  dietaryOrHelperNote?: string | null;
  sortOrder: number;
}

export interface WikiPage {
  id: number;
  slug: string;
  title: string;
  category: string;
  markdownContent: string;
  groupId?: number | null;
  groupName?: string | null;
  isKirchenvorstandOnly: boolean;
  enableBuffetList: boolean;
  buffetTitle?: string | null;
  updatedAt: string;
  updatedByUserId?: string | null;
  updatedByDisplayName?: string | null;
  buffetItems: WikiBuffetItem[];
  revisions?: WikiRevision[];
}

export interface ChatChannel {
  id: number;
  slug: string;
  name: string;
  topic?: string | null;
  groupId?: number | null;
  isDirectMessage: boolean;
  participantOneId?: string | null;
  participantTwoId?: string | null;
  createdAt: string;
}

export interface ChatMessage {
  id: number;
  channelId: number;
  senderUserId: string;
  senderDisplayName: string;
  content: string;
  replyToMessageId?: number | null;
  replyToSenderName?: string | null;
  replyToSnippet?: string | null;
  sentAt: string;
}

export interface ChatChannelSummary {
  channel: ChatChannel;
  displayTitle: string;
  unreadCount: number;
  lastMessage: ChatMessage | null;
}

export type TicketType = "Bug" | "Idea" | "Maintenance" | "Task";
export type TicketPriority = "Low" | "Medium" | "High";
export type TicketStatus =
  | "Open"
  | "Accepted"
  | "InProgress"
  | "Waiting"
  | "Closed"
  | "Rejected";

export interface TicketComment {
  id: number;
  ticketId: number;
  parentCommentId?: number | null;
  authorUserId: string;
  authorDisplayName: string;
  content: string;
  isAdminAuthor: boolean;
  createdAt: string;
}

export interface TicketChecklistItem {
  id: number;
  ticketId: number;
  title: string;
  isDone: boolean;
  sortOrder: number;
  completedByUserId?: string | null;
  completedByDisplayName?: string | null;
  completedAt?: string | null;
}

export interface SupportTicket {
  id: number;
  type: TicketType;
  priority: TicketPriority;
  status: TicketStatus;
  title: string;
  description: string;
  adminNotes?: string | null;
  affectedArea?: string | null;
  createdByUserId: string;
  createdByDisplayName: string;
  assignedToUserId?: string | null;
  assignedToDisplayName?: string | null;
  assignedToGroupId?: number | null;
  assignedToGroupName?: string | null;
  dueDate?: string | null;
  isPrivate: boolean;
  photoPath?: string | null;
  createdAt: string;
  updatedAt: string;
  closedAt?: string | null;
  comments: TicketComment[];
  checklistItems: TicketChecklistItem[];
}

export interface TicketSettings {
  defaultMaintenanceUserId?: string | null;
  defaultMaintenanceGroupId?: number | null;
}

export type CouncilTaskType = "Protokollant" | "Andacht";
export type CouncilProtocolStatus = "None" | "Draft" | "Approved";

export interface CouncilProtocolRevision {
  id: number;
  councilMeetingId: number;
  markdownContent: string;
  summary?: string | null;
  isApprovalSnapshot: boolean;
  editedAt: string;
  editedByUserId?: string | null;
  editedByDisplayName?: string | null;
}

export interface CouncilMeeting {
  id: number;
  title: string;
  startLocal: string;
  endLocal: string;
  location: string;
  agendaMarkdown?: string | null;
  notes?: string | null;
  minuteTakerUserId?: string | null;
  minuteTakerDisplayName?: string | null;
  devotionUserId?: string | null;
  devotionDisplayName?: string | null;
  devotionTopic?: string | null;
  protocolStatus: CouncilProtocolStatus;
  draftProtocolMarkdown?: string | null;
  draftProtocolFileName?: string | null;
  draftUpdatedAt?: string | null;
  approvedProtocolMarkdown?: string | null;
  approvedProtocolFileName?: string | null;
  protocolApprovedOn?: string | null;
  approvalNumber?: string | null;
  approvedInMeetingNote?: string | null;
  protocolApprovedAt?: string | null;
  revisions?: CouncilProtocolRevision[];
}

export interface UserInvitation {
  id: number;
  email: string;
  token: string;
  assignedRole: AppRole;
  targetGroupId?: number | null;
  targetGroupName?: string | null;
  invitedByDisplayName?: string | null;
  createdAt: string;
  expiresAt: string;
  acceptedAt?: string | null;
}

export interface OutboxEmail {
  id: number;
  toEmail: string;
  subject: string;
  htmlBody: string;
  actionUrl?: string | null;
  actionLabel?: string | null;
  createdAt: string;
  deliveredViaSmtp: boolean;
}

export type OnboardingStatus =
  | "NotStarted"
  | "InProgress"
  | "Paused"
  | "Completed"
  | "Dismissed";

export interface UserOnboardingState {
  userId: string;
  status: OnboardingStatus;
  currentTopicKey?: string | null;
  currentStepIndex: number;
  completedTopicKeys: string[];
  hideResumeBanner: boolean;
  updatedAt: string;
}
