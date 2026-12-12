import {
  AppRole,
  CalendarEvent,
  CalendarOccurrence,
  ChatChannelSummary,
  ChatMessage,
  CouncilMeeting,
  CouncilTaskType,
  CurrentUserContext,
  EventCategory,
  GroupCategory,
  GroupJoinMode,
  GroupMemberRole,
  OutboxEmail,
  ParishGroupWithMembers,
  RecurrencePattern,
  RsvpStatus,
  ServiceRoleType,
  SupportTicket,
  TicketPriority,
  TicketSettings,
  TicketStatus,
  TicketType,
  UserInvitation,
  UserOnboardingState,
  UserProfile,
  WikiPage,
  WorshipService,
} from "@/lib/types";

export interface WorshipAssignmentInput {
  roleType: ServiceRoleType;
  customRoleTitle?: string | null;
  assignedUserId?: string | null;
  assignedGroupId?: number | null;
  allowSelfSignup: boolean;
  notes?: string | null;
}

export interface SaveWorshipServiceInput {
  id?: number;
  title: string;
  liturgicalDay?: string | null;
  startLocal: string;
  endLocal: string;
  location: string;
  hasCommunion: boolean;
  hasBaptism: boolean;
  isFamilyService: boolean;
  hasChurchCoffee: boolean;
  specialFeatures?: string | null;
  offeringPurpose?: string | null;
  internalNotes?: string | null;
  assignments: WorshipAssignmentInput[];
}

export interface SaveCalendarEventInput {
  id?: number;
  title: string;
  description?: string | null;
  location?: string | null;
  startLocal: string;
  endLocal: string;
  allDay: boolean;
  category: EventCategory;
  groupId?: number | null;
  isPublicToParish: boolean;
  recurrencePattern: RecurrencePattern;
  recurrenceUntil?: string | null;
}

export interface CreateGroupInput {
  name: string;
  description: string;
  category: GroupCategory;
  joinMode: GroupJoinMode;
  regularScheduleText?: string | null;
  meetingPlace?: string | null;
}

export interface SaveWikiPageInput {
  id?: number;
  title: string;
  category: string;
  markdownContent: string;
  groupId?: number | null;
  isKirchenvorstandOnly?: boolean;
  enableBuffetList: boolean;
  buffetTitle?: string | null;
  revisionSummary?: string | null;
}

export interface CreateTicketInput {
  type: TicketType;
  priority: TicketPriority;
  title: string;
  description: string;
  affectedArea?: string | null;
  assignedToUserId?: string | null;
  assignedToGroupId?: number | null;
  dueDate?: string | null;
  isPrivate: boolean;
  photoPath?: string | null;
}

export interface SaveCouncilMeetingInput {
  id?: number;
  title: string;
  startLocal: string;
  endLocal: string;
  location: string;
  agendaMarkdown?: string | null;
  notes?: string | null;
  minuteTakerUserId?: string | null;
  devotionUserId?: string | null;
  devotionTopic?: string | null;
}

export interface DashboardSnapshot {
  nextWorship: WorshipService | null;
  openSlots: Array<{ service: WorshipService; assignment: WorshipService["assignments"][number] }>;
  upcomingOccurrences: CalendarOccurrence[];
  myGroups: ParishGroupWithMembers[];
  buffetPages: WikiPage[];
  nextCouncilMeeting: CouncilMeeting | null;
  assignedTickets: SupportTicket[];
  createdTickets: SupportTicket[];
  pendingRegistrationsCount: number;
  unreadChatCount: number;
}

export interface ParishStore {
  getCurrentUser(): Promise<CurrentUserContext | null>;
  getProfileById(userId: string): Promise<UserProfile | null>;
  getApprovedProfiles(): Promise<UserProfile[]>;
  getAllProfilesForAdmin(): Promise<UserProfile[]>;
  getRegistrationRequests(): Promise<UserProfile[]>;
  getPendingRegistrationsCount(): Promise<number>;
  approveRegistration(targetUserId: string, approverUserId: string): Promise<void>;
  rejectRegistration(targetUserId: string, approverUserId: string): Promise<void>;
  updateOwnProfile(
    userId: string,
    patch: {
      displayName: string;
      phoneNumber?: string | null;
      phoneVisibleToMembers: boolean;
      bio?: string | null;
      receiveTicketCommentEmails: boolean;
    }
  ): Promise<void>;
  updateUserAdmin(
    targetUserId: string,
    patch: { roles: AppRole[]; isActive: boolean }
  ): Promise<void>;

  getDashboardSnapshot(user: CurrentUserContext): Promise<DashboardSnapshot>;

  // Worship
  getWorshipServices(): Promise<WorshipService[]>;
  saveWorshipService(input: SaveWorshipServiceInput, user: CurrentUserContext): Promise<WorshipService>;
  deleteWorshipService(serviceId: number, user: CurrentUserContext): Promise<void>;
  selfSignupWorshipSlot(assignmentId: number, user: CurrentUserContext): Promise<void>;
  releaseWorshipSlot(assignmentId: number, user: CurrentUserContext): Promise<void>;

  // Calendar & ICS
  getCalendarEventsForUser(user: CurrentUserContext): Promise<CalendarEvent[]>;
  getOccurrencesForUser(
    user: CurrentUserContext,
    rangeStart: string,
    rangeEnd: string,
    filter?: { includeWorship?: boolean; onlyMyGroups?: boolean; category?: string }
  ): Promise<CalendarOccurrence[]>;
  saveCalendarEvent(input: SaveCalendarEventInput, user: CurrentUserContext): Promise<CalendarEvent>;
  deleteCalendarEvent(eventId: number, user: CurrentUserContext): Promise<void>;
  cancelOccurrenceDate(eventId: number, dateStr: string, user: CurrentUserContext): Promise<void>;
  setEventRsvp(
    eventId: number,
    occurrenceDate: string,
    status: RsvpStatus,
    user: CurrentUserContext
  ): Promise<void>;

  // Groups
  getAllGroups(): Promise<ParishGroupWithMembers[]>;
  getGroupById(groupId: number): Promise<ParishGroupWithMembers | null>;
  createGroup(input: CreateGroupInput, user: CurrentUserContext): Promise<ParishGroupWithMembers>;
  updateGroup(
    groupId: number,
    patch: Partial<CreateGroupInput>,
    user: CurrentUserContext
  ): Promise<void>;
  joinOrRequestGroup(groupId: number, user: CurrentUserContext): Promise<MembershipResult>;
  leaveGroup(groupId: number, user: CurrentUserContext): Promise<void>;
  approveMembership(groupId: number, targetUserId: string, user: CurrentUserContext): Promise<void>;
  rejectOrRemoveMembership(groupId: number, targetUserId: string, user: CurrentUserContext): Promise<void>;
  setMemberRole(
    groupId: number,
    targetUserId: string,
    role: GroupMemberRole,
    user: CurrentUserContext
  ): Promise<void>;

  // Wiki & Buffet
  getAccessibleWikiPages(user: CurrentUserContext): Promise<WikiPage[]>;
  getWikiPageBySlug(slug: string, user: CurrentUserContext): Promise<WikiPage | null>;
  saveWikiPage(input: SaveWikiPageInput, user: CurrentUserContext): Promise<WikiPage>;
  addBuffetItem(
    wikiPageId: number,
    itemName: string,
    dietaryOrHelperNote: string | null,
    user: CurrentUserContext
  ): Promise<void>;
  claimBuffetItem(
    itemId: number,
    dietaryOrHelperNote: string | null,
    user: CurrentUserContext
  ): Promise<void>;
  unclaimBuffetItem(itemId: number, user: CurrentUserContext): Promise<void>;
  deleteBuffetItem(itemId: number, user: CurrentUserContext): Promise<void>;

  // Chat
  getChatChannelsForUser(user: CurrentUserContext): Promise<ChatChannelSummary[]>;
  getTotalUnreadChatCount(user: CurrentUserContext): Promise<number>;
  getChatMessages(channelId: number, user: CurrentUserContext): Promise<ChatMessage[]>;
  sendChatMessage(
    channelId: number,
    content: string,
    replyToMessageId: number | null,
    user: CurrentUserContext
  ): Promise<ChatMessage>;
  markChannelRead(channelId: number, user: CurrentUserContext): Promise<void>;
  getOrCreateDirectMessageChannel(
    partnerUserId: string,
    user: CurrentUserContext
  ): Promise<number>;

  // Tickets
  getTicketsForUser(user: CurrentUserContext): Promise<SupportTicket[]>;
  getTicketById(ticketId: number, user: CurrentUserContext): Promise<SupportTicket | null>;
  createTicket(input: CreateTicketInput, user: CurrentUserContext): Promise<SupportTicket>;
  updateTicket(
    ticketId: number,
    patch: {
      status?: TicketStatus;
      priority?: TicketPriority;
      assignedToUserId?: string | null;
      assignedToGroupId?: number | null;
      dueDate?: string | null;
      adminNotes?: string | null;
    },
    user: CurrentUserContext
  ): Promise<void>;
  addTicketComment(
    ticketId: number,
    content: string,
    parentCommentId: number | null,
    user: CurrentUserContext
  ): Promise<void>;
  addTicketChecklistItem(ticketId: number, title: string, user: CurrentUserContext): Promise<void>;
  toggleTicketChecklistItem(itemId: number, user: CurrentUserContext): Promise<void>;
  deleteTicketChecklistItem(itemId: number, user: CurrentUserContext): Promise<void>;
  getTicketSettings(): Promise<TicketSettings>;
  updateTicketSettings(settings: TicketSettings, user: CurrentUserContext): Promise<void>;

  // Kirchenvorstand
  getCouncilMeetings(user: CurrentUserContext): Promise<CouncilMeeting[]>;
  getCouncilMeetingById(id: number, user: CurrentUserContext): Promise<CouncilMeeting | null>;
  saveCouncilMeeting(input: SaveCouncilMeetingInput, user: CurrentUserContext): Promise<CouncilMeeting>;
  deleteCouncilMeeting(id: number, user: CurrentUserContext): Promise<void>;
  claimCouncilTask(meetingId: number, taskType: CouncilTaskType, user: CurrentUserContext): Promise<void>;
  releaseCouncilTask(meetingId: number, taskType: CouncilTaskType, user: CurrentUserContext): Promise<void>;
  saveCouncilDraftProtocol(
    meetingId: number,
    markdown: string,
    summary: string | null,
    user: CurrentUserContext
  ): Promise<void>;
  approveCouncilProtocol(
    meetingId: number,
    input: {
      approvalNumber: string;
      approvedOn: string;
      approvedInMeetingNote?: string | null;
      finalMarkdown?: string | null;
    },
    user: CurrentUserContext
  ): Promise<void>;

  // Invitations & Outbox & Onboarding
  getInvitations(user: CurrentUserContext): Promise<UserInvitation[]>;
  getInvitationByToken(token: string): Promise<UserInvitation | null>;
  createInvitation(
    input: { email: string; assignedRole: AppRole; targetGroupId?: number | null },
    user: CurrentUserContext
  ): Promise<UserInvitation>;
  revokeInvitation(id: number, user: CurrentUserContext): Promise<void>;
  getOutboxEmails(user: CurrentUserContext): Promise<OutboxEmail[]>;
  getOnboardingState(userId: string): Promise<UserOnboardingState>;
  saveOnboardingState(state: UserOnboardingState): Promise<void>;
  exportAllDataForAdmin(user: CurrentUserContext): Promise<Record<string, unknown>>;
}

export type MembershipResult = "joined" | "requested" | "already_member";
