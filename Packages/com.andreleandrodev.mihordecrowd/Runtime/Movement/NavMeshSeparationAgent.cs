using System;
using MiHordeCrowd.Separation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.AI;

namespace MiHordeCrowd.Movement
{
    /*
     * Drop this next to a NavMeshAgent and nothing else has to change.
     * It does not replace, wrap or subclass whatever behaviour already drives the agent's destination, it only turns the built in avoidance off
     * and feeds the separation push back in, so existing enemy scripts keep working untouched.
     *
     * The radius is its own serialized value rather than a read of NavMeshAgent.radius, because that radius is also the clearance the pathfinder keeps from walls.
     * Shrinking it to let a horde pack tighter would quietly change how everything paths around corners.
     * Reset and the context menu seed it from the agent, so the default matches and only a deliberate change diverges.
     */
    /// <summary>
    /// Makes a NavMeshAgent take part in the SeparationSystem instead of using its own local avoidance.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [DisallowMultipleComponent]
    public class NavMeshSeparationAgent : MonoBehaviour, ISeparationBody
    {

        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private SeparationSettings group;
        [SerializeField] private float separationRadius = .5f;
        [SerializeField] private bool disableBuiltInAvoidance = true;
        [SerializeField] private SeparationApplyMode applyMode = SeparationApplyMode.NAVMESH_MOVE;

        private int _separationIndex = -1;
        private bool _separationEnabled = true;
        private bool _settled;
        private bool _wantsToMove = true;
        private bool _hasGoal;
        private Vector3 _goal;

        /// <summary>
        /// Raised when the system decides this agent is or is no longer walled in by neighbours that already
        /// stopped trying to reach the same goal. Only raised on a change, never every frame.
        /// </summary>
        public event Action<bool> SeparationSettledChanged;

        /// <summary>
        /// Slot this agent occupies in its group's arrays. Written by the SeparationSystem only.
        /// </summary>
        public int SeparationIndex
        {
            get => _separationIndex;
            set => _separationIndex = value;
        }

        /// <summary>
        /// The settings asset naming which crowd this agent separates within, or null for the system's default.
        /// </summary>
        public SeparationSettings GroupSettings => group;

        /// <summary>
        /// How much room this agent wants around itself, independent of the navmesh radius used for path clearance.
        /// </summary>
        public float SeparationRadius => separationRadius;

        /// <summary>
        /// The transform the system samples from, and writes to in the batched hand off.
        /// </summary>
        public Transform SeparationTransform => transform;

        /// <summary>
        /// Whether this agent is currently taking part in separation at all.
        /// </summary>
        public bool SeparationEnabled => _separationEnabled;

        /// <summary>
        /// Whether this agent is currently trying to advance. Whatever drives the agent sets this,
        /// and the system takes it as given rather than trying to work it out from movement.
        /// </summary>
        public bool WantsToMove => _wantsToMove;

        /// <summary>
        /// Whether the system has settled this agent, because it said it was not advancing or because the
        /// neighbours between it and its goal have settled.
        /// </summary>
        public bool IsSeparationSettled => _settled;

        /*
         * The goal is pushed in rather than read off agent.destination, because destination is a call out to native
         * and this is sampled once per body per tick. Whatever is driving the agent already knows where it sent it.
         */
        /// <summary>
        /// Whether anything has told this agent where it is heading.
        /// </summary>
        public bool HasSeparationGoal => _hasGoal;

        /// <summary>
        /// Where this agent is trying to get to.
        /// </summary>
        public float3 SeparationGoal => _goal;

        /// <summary>
        /// Tells the system where this agent is heading, so it can work out whether the neighbours in its way
        /// are between it and that goal.
        /// </summary>
        /// <param name="value">The world position the agent is trying to reach.</param>
        public void SetSeparationGoal(Vector3 value)
        {
            _goal = value;
            _hasGoal = true;
        }

        /// <summary>
        /// Forgets the goal, which reads as this agent having nowhere in particular to be.
        /// </summary>
        public void ClearSeparationGoal() => _hasGoal = false;

        /// <summary>
        /// Tells the system whether this agent is trying to advance. An agent that is not settles outright and
        /// stops shoving the crowd, and the agents behind it settle in turn.
        /// </summary>
        /// <param name="value">False when the agent is stopped, arrived, staggered or otherwise not advancing.</param>
        public void SetWantsToMove(bool value) => _wantsToMove = value;

        /// <summary>
        /// Called by the system when this agent's blocked state changes.
        /// </summary>
        /// <param name="blocked">True when the agent should stop trying to advance.</param>
        public void SetSeparationSettled(bool settled)
        {
            if (_settled == settled) return;

            _settled = settled;
            SeparationSettledChanged?.Invoke(settled);
        }

        /// <summary>
        /// Applies the push the system computed for this agent, projected back onto the navmesh.
        /// </summary>
        /// <param name="push">Push velocity in world units per second.</param>
        /// <param name="deltaTime">Frame time to scale the push by.</param>
        public void ApplySeparationPush(float3 push, float deltaTime) => agent.ApplySeparationPush(push, deltaTime, applyMode);

        /// <summary>
        /// Drops this agent out of separation entirely, or puts it back in. An agent that is out is not sampled,
        /// not solved against and not pushed, which is the cheapest state for something standing still.
        /// </summary>
        /// <param name="value">True to take part, false to drop out.</param>
        public void SetSeparationEnabled(bool value)
        {
            if (_separationEnabled == value) return;

            _separationEnabled = value;

            if (!isActiveAndEnabled) return;

            if (value) SeparationSystem.Register(this);
            else SeparationSystem.Unregister(this);
        }

        /// <summary>
        /// Moves this agent into a different crowd, re-registering it so the change takes effect this frame.
        /// </summary>
        /// <param name="value">The settings asset naming the group to join, or null for the system's default.</param>
        public void SetGroup(SeparationSettings value)
        {
            if (group == value) return;

            bool wasRegistered = _separationEnabled && isActiveAndEnabled;

            if (wasRegistered) SeparationSystem.Unregister(this);

            group = value;

            if (wasRegistered) SeparationSystem.Register(this);
        }

        /// <summary>
        /// Switches the hand off at runtime, so a benchmark can compare them without respawning the crowd.
        /// </summary>
        /// <param name="value">The hand off to use from now on.</param>
        public void SetApplyMode(SeparationApplyMode value) => applyMode = value;

        [ContextMenu("Match Radius To Agent")]
        private void MatchRadiusToAgent()
        {
            agent = agent ? agent : GetComponent<NavMeshAgent>();
            separationRadius = agent ? agent.radius : separationRadius;
        }

        private void Reset() => MatchRadiusToAgent();

        private void OnEnable()
        {
            agent = agent ? agent : GetComponent<NavMeshAgent>();

            if (disableBuiltInAvoidance) agent.DisableBuiltInAvoidance();

            if (_separationEnabled) SeparationSystem.Register(this);
        }

        private void OnDisable()
        {
            if (_separationEnabled) SeparationSystem.Unregister(this);

            /*
             * Cleared on the way out so a pooled agent does not come back still believing it is walled in by a
             * crowd that was standing somewhere else entirely. Raised rather than assigned, because whatever
             * stopped the agent on the way in is listening for this and will otherwise leave it stopped forever,
             * which is a pooled enemy that respawns and never moves again.
             */
            SetSeparationSettled(false);
            _wantsToMove = true;
            _hasGoal = false;
        }

    }
}
