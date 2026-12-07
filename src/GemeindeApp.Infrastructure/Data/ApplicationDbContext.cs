using GemeindeApp.Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserInvitation> UserInvitations => Set<UserInvitation>();
    public DbSet<OutboxEmail> OutboxEmails => Set<OutboxEmail>();
    public DbSet<ParishGroup> ParishGroups => Set<ParishGroup>();
    public DbSet<GroupMembership> GroupMemberships => Set<GroupMembership>();
    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();
    public DbSet<EventRsvp> EventRsvps => Set<EventRsvp>();
    public DbSet<WorshipService> WorshipServices => Set<WorshipService>();
    public DbSet<ServiceAssignment> ServiceAssignments => Set<ServiceAssignment>();
    public DbSet<WikiPage> WikiPages => Set<WikiPage>();
    public DbSet<WikiRevision> WikiRevisions => Set<WikiRevision>();
    public DbSet<WikiBuffetItem> WikiBuffetItems => Set<WikiBuffetItem>();
    public DbSet<ChatChannel> ChatChannels => Set<ChatChannel>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ChatReadReceipt> ChatReadReceipts => Set<ChatReadReceipt>();
    public DbSet<CmsPage> CmsPages => Set<CmsPage>();
    public DbSet<CmsBlock> CmsBlocks => Set<CmsBlock>();
    public DbSet<CmsContactPerson> CmsContacts => Set<CmsContactPerson>();
    public DbSet<CmsNewsItem> CmsNewsItems => Set<CmsNewsItem>();
    public DbSet<CmsNewsletterIssue> CmsNewsletterIssues => Set<CmsNewsletterIssue>();
    public DbSet<CmsNewsletterSubscriber> CmsNewsletterSubscribers => Set<CmsNewsletterSubscriber>();
    public DbSet<CmsSermon> CmsSermons => Set<CmsSermon>();
    public DbSet<CmsMediaAsset> CmsMediaAssets => Set<CmsMediaAsset>();
    public DbSet<CouncilMeeting> CouncilMeetings => Set<CouncilMeeting>();
    public DbSet<CouncilProtocolRevision> CouncilProtocolRevisions => Set<CouncilProtocolRevision>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketChecklistItem> TicketChecklistItems => Set<TicketChecklistItem>();
    public DbSet<TicketSettings> TicketSettings => Set<TicketSettings>();
    public DbSet<UserOnboardingState> UserOnboardingStates => Set<UserOnboardingState>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<UserInvitation>(entity =>
        {
            entity.HasIndex(x => x.Token).IsUnique();
            entity.HasOne(x => x.TargetGroup)
                .WithMany()
                .HasForeignKey(x => x.TargetGroupId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.InvitedByUser)
                .WithMany()
                .HasForeignKey(x => x.InvitedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<GroupMembership>(entity =>
        {
            entity.HasIndex(x => new { x.GroupId, x.UserId }).IsUnique();
            entity.HasOne(x => x.Group)
                .WithMany(g => g.Memberships)
                .HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CalendarEvent>(entity =>
        {
            entity.HasOne(x => x.Group)
                .WithMany(g => g.Events)
                .HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EventRsvp>(entity =>
        {
            entity.HasIndex(x => new { x.CalendarEventId, x.OccurrenceDate, x.UserId }).IsUnique();
            entity.HasOne(x => x.CalendarEvent)
                .WithMany(e => e.Rsvps)
                .HasForeignKey(x => x.CalendarEventId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ServiceAssignment>(entity =>
        {
            entity.HasOne(x => x.WorshipService)
                .WithMany(s => s.Assignments)
                .HasForeignKey(x => x.WorshipServiceId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.AssignedUser)
                .WithMany()
                .HasForeignKey(x => x.AssignedUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.AssignedGroup)
                .WithMany()
                .HasForeignKey(x => x.AssignedGroupId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<WikiPage>(entity =>
        {
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasOne(x => x.Group)
                .WithMany(g => g.WikiPages)
                .HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.UpdatedByUser)
                .WithMany()
                .HasForeignKey(x => x.UpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<WikiRevision>(entity =>
        {
            entity.HasOne(x => x.WikiPage)
                .WithMany(p => p.Revisions)
                .HasForeignKey(x => x.WikiPageId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.EditedByUser)
                .WithMany()
                .HasForeignKey(x => x.EditedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<WikiBuffetItem>(entity =>
        {
            entity.HasOne(x => x.WikiPage)
                .WithMany(p => p.BuffetItems)
                .HasForeignKey(x => x.WikiPageId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.ClaimedByUser)
                .WithMany()
                .HasForeignKey(x => x.ClaimedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ChatChannel>(entity =>
        {
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasOne(x => x.Group)
                .WithMany(g => g.ChatChannels)
                .HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ChatMessage>(entity =>
        {
            entity.HasOne(x => x.Channel)
                .WithMany(c => c.Messages)
                .HasForeignKey(x => x.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.SenderUser)
                .WithMany()
                .HasForeignKey(x => x.SenderUserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.ReplyToMessage)
                .WithMany()
                .HasForeignKey(x => x.ReplyToMessageId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ChatReadReceipt>(entity =>
        {
            entity.HasIndex(x => new { x.ChannelId, x.UserId }).IsUnique();
            entity.HasOne(x => x.Channel)
                .WithMany(c => c.ReadReceipts)
                .HasForeignKey(x => x.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CmsPage>(entity =>
        {
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasOne(x => x.ParentPage)
                .WithMany(p => p.ChildPages)
                .HasForeignKey(x => x.ParentPageId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.UpdatedByUser)
                .WithMany()
                .HasForeignKey(x => x.UpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<CmsBlock>(entity =>
        {
            entity.HasOne(x => x.CmsPage)
                .WithMany(p => p.Blocks)
                .HasForeignKey(x => x.CmsPageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CmsNewsItem>(entity =>
        {
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        builder.Entity<CmsNewsletterSubscriber>(entity =>
        {
            entity.HasIndex(x => x.Email).IsUnique();
        });

        builder.Entity<CmsSermon>(entity =>
        {
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        builder.Entity<CmsMediaAsset>(entity =>
        {
            entity.HasIndex(x => x.FileName).IsUnique();
            entity.HasOne(x => x.UploadedByUser)
                .WithMany()
                .HasForeignKey(x => x.UploadedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<CouncilMeeting>(entity =>
        {
            entity.HasIndex(x => x.StartLocal);
            entity.HasIndex(x => x.ProtocolStatus);
            entity.HasOne(x => x.MinuteTakerUser)
                .WithMany()
                .HasForeignKey(x => x.MinuteTakerUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.DevotionUser)
                .WithMany()
                .HasForeignKey(x => x.DevotionUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.DraftUpdatedByUser)
                .WithMany()
                .HasForeignKey(x => x.DraftUpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.ProtocolApprovedByUser)
                .WithMany()
                .HasForeignKey(x => x.ProtocolApprovedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<CouncilProtocolRevision>(entity =>
        {
            entity.HasOne(x => x.CouncilMeeting)
                .WithMany(m => m.ProtocolRevisions)
                .HasForeignKey(x => x.CouncilMeetingId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.EditedByUser)
                .WithMany()
                .HasForeignKey(x => x.EditedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<SupportTicket>(entity =>
        {
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.Priority);
            entity.HasIndex(x => x.AssignedToUserId);
            entity.HasIndex(x => x.AssignedToGroupId);
            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.AssignedToUser)
                .WithMany()
                .HasForeignKey(x => x.AssignedToUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.AssignedToGroup)
                .WithMany()
                .HasForeignKey(x => x.AssignedToGroupId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.StatusUpdatedByUser)
                .WithMany()
                .HasForeignKey(x => x.StatusUpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TicketChecklistItem>(entity =>
        {
            entity.HasIndex(x => x.TicketId);
            entity.HasOne(x => x.Ticket)
                .WithMany(t => t.ChecklistItems)
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.CompletedByUser)
                .WithMany()
                .HasForeignKey(x => x.CompletedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TicketSettings>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasOne(x => x.DefaultMaintenanceUser)
                .WithMany()
                .HasForeignKey(x => x.DefaultMaintenanceUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.DefaultMaintenanceGroup)
                .WithMany()
                .HasForeignKey(x => x.DefaultMaintenanceGroupId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TicketComment>(entity =>
        {
            entity.HasOne(x => x.Ticket)
                .WithMany(t => t.Comments)
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.ParentComment)
                .WithMany()
                .HasForeignKey(x => x.ParentCommentId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.AuthorUser)
                .WithMany()
                .HasForeignKey(x => x.AuthorUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserOnboardingState>(entity =>
        {
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.CurrentTopicKey).HasMaxLength(64);
            entity.Property(x => x.CompletedTopicKeysCsv).HasMaxLength(1000);
            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
