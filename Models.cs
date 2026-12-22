using System;
using System.Collections.Generic;

namespace NotPipeWP.Core
{
    /// <summary>
    /// Video list item. Use -1 for Views if the API does not provide it.
    /// Public get-only properties so the types can be used directly in XAML bindings.
    /// </summary>
    public class VideoInfo
    {
        public VideoInfo(string id, string title, string thumbnail, string channel, string channelThumbnail,
                         string channelId, string duration, long views, DateTime? publishedAt)
        {
            Id = id;
            Title = title ?? "";
            Thumbnail = thumbnail ?? "";
            Channel = channel ?? "";
            ChannelThumbnail = channelThumbnail ?? "";
            ChannelId = channelId ?? "";
            Duration = duration ?? "";
            Views = views;
            PublishedAt = publishedAt;
        }

        public string Id { get; private set; }
        public string Title { get; private set; }
        public string Thumbnail { get; private set; }
        public string Channel { get; private set; }
        public string ChannelThumbnail { get; private set; }
        public string ChannelId { get; private set; }
        public string Duration { get; private set; }
        public long Views { get; private set; }
        public DateTime? PublishedAt { get; private set; }

        /// <summary>"Channel · 1,2 млн просмотров · 3 года назад"</summary>
        public string MetaText
        {
            get { return Util.BuildMeta(Channel, Views, PublishedAt); }
        }
    }

    public class Video : VideoInfo
    {
        public Video(string id, string title, string thumbnail, string channel, string channelThumbnail,
                     string channelId, int length, long views, DateTime? publishedAt, string description,
                     int likes, int subscribers, string videoUrl, List<VideoInfo> related, List<Comment> comments)
            : this(id, title, thumbnail, channel, channelThumbnail, channelId, Util.FormatDuration(length), length,
                   views, publishedAt, description, likes, subscribers, videoUrl, related, comments)
        {
        }

        public Video(string id, string title, string thumbnail, string channel, string channelThumbnail,
                     string channelId, string duration, int length, long views, DateTime? publishedAt,
                     string description, int likes, int subscribers, string videoUrl, List<VideoInfo> related,
                     List<Comment> comments)
            : base(id, title, thumbnail, channel, channelThumbnail, channelId, duration, views, publishedAt)
        {
            Description = description ?? "";
            Likes = likes;
            Subscribers = subscribers;
            VideoUrl = videoUrl ?? "";
            Related = related;
            Comments = comments;
            Length = length;
        }

        public int Likes { get; private set; }
        public int Subscribers { get; private set; }
        public int Length { get; private set; }
        public string Description { get; private set; }

        /// <summary>Default 360p stream URL, empty if it needs another request.</summary>
        public string VideoUrl { get; private set; }

        public List<VideoInfo> Related { get; private set; }
        public List<Comment> Comments { get; private set; }
    }

    public class Comment
    {
        public Comment(string channel, string channelThumbnail, string content, DateTime? publishedAt, string channelId)
        {
            Channel = channel ?? "";
            ChannelThumbnail = channelThumbnail ?? "";
            Content = content ?? "";
            PublishedAt = publishedAt;
            ChannelId = channelId ?? "";
        }

        public string Channel { get; private set; }
        public string ChannelThumbnail { get; private set; }
        public string Content { get; private set; }
        public DateTime? PublishedAt { get; private set; }
        public string ChannelId { get; private set; }

        public string AgeText
        {
            get { return Util.TimeAgo(PublishedAt); }
        }
    }

    public class Channel
    {
        public Channel(string id, string title, string thumbnail, string banner, string description,
                       int subscriberCount, List<VideoInfo> videos)
        {
            Id = id ?? "";
            Title = title ?? "";
            Thumbnail = thumbnail ?? "";
            Banner = banner ?? "";
            Description = description ?? "";
            SubscriberCount = subscriberCount;
            Videos = videos ?? new List<VideoInfo>();
        }

        public string Id { get; private set; }
        public string Title { get; private set; }
        public string Thumbnail { get; private set; }
        public string Banner { get; private set; }
        public string Description { get; private set; }
        public int SubscriberCount { get; private set; }
        public List<VideoInfo> Videos { get; private set; }
    }
}
