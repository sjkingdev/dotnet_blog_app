import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { postsQuery } from '../queries.js';
import PostMeta from '../components/PostMeta.jsx';

export default function Home() {
  const { data: posts, isPending, error } = useQuery(postsQuery);

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;
  if (!posts.length) return <p className="status">No posts yet.</p>;

  return (
    <section>
      <h1 className="page__title">Latest posts</h1>
      {posts.map((post) => (
        <article key={post.id} className="card">
          {post.imageUrl && <img className="card__image" src={post.imageUrl} alt="" />}
          <h2 className="card__title">
            <Link to="/posts/$postId" params={{ postId: String(post.id) }}>{post.title}</Link>
          </h2>
          <PostMeta post={post} />
          <p className="card__excerpt">
            {post.body.slice(0, 180)}
            {post.body.length > 180 && '…'}
          </p>
        </article>
      ))}
    </section>
  );
}
