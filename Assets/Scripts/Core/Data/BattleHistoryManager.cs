using System;
using System.Collections.Generic;
using System.Linq;
using Core;
using Core.Enums;
using UnityEngine;

namespace Core.Data
{
    public class BattleHistoryManager : SingletonMonoBehaviour<BattleHistoryManager>
    {
        [SerializeField] private List<MatchRecord> _matchHistory = new();
        private MatchRecord _currentMatch;

        public IReadOnlyList<MatchRecord> MatchHistory => _matchHistory;
        public MatchRecord CurrentMatch => _currentMatch;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // A retry can be abandoned. Keep the completed result until its replacement finishes.
        internal MatchRecord DebugRetryOriginal { get; private set; }

        internal void DebugRestoreRounds(MatchRecord source, int count, MatchRecord previouslySaved)
        {
            DebugRetryOriginal = source.IsCompleted ? source : previouslySaved;
            _currentMatch.RestoreTimes(source.StartTime, null);
            // RoundRecord is immutable. Keep the original round numbers, hands and timestamps.
            for (int i = 0; i < count; ++i)
                _currentMatch.Rounds.Add(source.Rounds[i]);
        }
#endif

        protected override void OnAwake()
        {
            LoadFromPlayerPrefs();
        }

        #region Match Lifecycle

        public void StartNewMatch(TournamentStage stage)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DebugRetryOriginal = null;
#endif
            _currentMatch = new MatchRecord(stage);
            Debug.Log($"[BattleHistory] 새 매치 시작: {stage}");
        }

        public void RecordRound(HandType playerHand, HandType opponentHand, GameResult result)
        {
            if (_currentMatch == null)
            {
                Debug.LogWarning("[BattleHistory] 매치가 시작되지 않음!");
                return;
            }

            _currentMatch.AddRound(playerHand, opponentHand, result);
            
            Debug.Log($"[BattleHistory] 라운드 기록: {playerHand} vs {opponentHand} = {result}");
        }

        public void CompleteMatch(GameResult finalResult)
        {
            if (_currentMatch == null) return;

            _currentMatch.Complete(finalResult);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DebugRetryOriginal != null && _matchHistory.Count > 0 &&
                ReferenceEquals(_matchHistory[_matchHistory.Count - 1], DebugRetryOriginal))
                _matchHistory.RemoveAt(_matchHistory.Count - 1);
            DebugRetryOriginal = null;
#endif
            _matchHistory.Add(_currentMatch);

            Debug.Log($"[BattleHistory] 매치 완료: {_currentMatch.Stage} - {finalResult}");
            Debug.Log(_currentMatch.GetStatistics().ToString());

            SaveToPlayerPrefs();
            _currentMatch = null;
        }

        #endregion

        #region Statistics

        public MatchStatistics GetCurrentMatchStats()
        {
            return _currentMatch?.GetStatistics() ?? default;
        }

        public BattleStatistics GetTotalStats()
        {
            var stats = new BattleStatistics
            {
                TotalMatches = _matchHistory.Count
            };

            foreach (var match in _matchHistory)
            {
                var matchStats = match.GetStatistics();
                stats.TotalRounds += matchStats.TotalRounds;
                stats.TotalWins += matchStats.Wins;
                stats.TotalLoses += matchStats.Loses;
                stats.TotalDraws += matchStats.Draws;
                stats.RockCount += matchStats.RockCount;
                stats.PaperCount += matchStats.PaperCount;
                stats.ScissorsCount += matchStats.ScissorsCount;
            }

            // 매치 승패 (라운드 X)
            stats.MatchWins = _matchHistory.Count(m => m.FinalResult == GameResult.Win);
            stats.MatchLoses = _matchHistory.Count(m => m.FinalResult == GameResult.Lose);

            return stats;
        }

        public List<MatchRecord> GetMatchesByStage(TournamentStage stage)
        {
            return _matchHistory.Where(m => m.Stage == stage).ToList();
        }

        #endregion

        #region Persistence

        private const string SAVE_KEY = "BattleHistory";

        public void SaveToPlayerPrefs()
        {
            var data = new BattleHistorySaveData
            {
                Matches = _matchHistory.Select(m => MatchRecordToSaveData(m)).ToList()
            };
            
            string json = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(SAVE_KEY, json);
            PlayerPrefs.Save();
        }

        public void LoadFromPlayerPrefs()
        {
            if (!PlayerPrefs.HasKey(SAVE_KEY)) return;

            BattleHistorySaveData data;
            try
            {
                data = JsonUtility.FromJson<BattleHistorySaveData>(PlayerPrefs.GetString(SAVE_KEY));
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("[BattleHistory] 저장 데이터가 손상되어 무시합니다.");
                return;
            }

            if (data?.Matches == null)
            {
                Debug.LogWarning("[BattleHistory] 저장 데이터가 손상되어 무시합니다.");
                return;
            }

            _matchHistory.Clear();
            int skipped = 0;
            foreach (var matchData in data.Matches)
            {
                if (TryRestoreMatch(matchData, out var record))
                    _matchHistory.Add(record);
                else
                    skipped++;
            }

            if (skipped > 0)
                Debug.LogWarning($"[BattleHistory] 손상된 매치 기록 {skipped}개를 건너뛰었습니다.");

            Debug.Log($"[BattleHistory] 기록 로드: {_matchHistory.Count}개 매치");
        }

        public void ClearHistory()
        {
            _matchHistory.Clear();
            PlayerPrefs.DeleteKey(SAVE_KEY);
            PlayerPrefs.Save();
            Debug.Log("[BattleHistory] 기록 초기화");
        }

        #endregion

        #region Save Data Conversion

        private MatchRecordSaveData MatchRecordToSaveData(MatchRecord record)
        {
            return new MatchRecordSaveData
            {
                Stage = (int)record.Stage,
                FinalResult = record.FinalResult.HasValue ? (int)record.FinalResult.Value : -1,
                StartTime = record.StartTime.ToBinary(),
                EndTime = record.EndTime?.ToBinary() ?? 0,
                Rounds = record.Rounds.Select(r => new RoundRecordSaveData
                {
                    PlayerHand = (int)r.PlayerHand,
                    OpponentHand = (int)r.OpponentHand,
                    Result = (int)r.Result,
                    RoundNumber = r.RoundNumber
                }).ToList()
            };
        }

        private static bool TryRestoreMatch(MatchRecordSaveData data, out MatchRecord record)
        {
            record = null;
            if (data == null || data.Rounds == null ||
                !Enum.IsDefined(typeof(TournamentStage), data.Stage) ||
                (data.FinalResult != -1 && !Enum.IsDefined(typeof(GameResult), data.FinalResult)))
                return false;

            DateTime startTime;
            DateTime? endTime;
            try
            {
                startTime = DateTime.FromBinary(data.StartTime);
                endTime = data.EndTime == 0 ? (DateTime?)null : DateTime.FromBinary(data.EndTime);
            }
            catch (ArgumentException)
            {
                return false;
            }
            if (startTime == DateTime.MinValue ||
                (data.FinalResult >= 0 && !endTime.HasValue) ||
                (endTime.HasValue && endTime.Value < startTime))
                return false;

            foreach (var round in data.Rounds)
            {
                if (round == null || !Enum.IsDefined(typeof(HandType), round.PlayerHand) ||
                    !Enum.IsDefined(typeof(HandType), round.OpponentHand) ||
                    !Enum.IsDefined(typeof(GameResult), round.Result))
                    return false;
            }

            record = new MatchRecord((TournamentStage)data.Stage);
            
            foreach (var roundData in data.Rounds)
            {
                record.AddRound(
                    (HandType)roundData.PlayerHand,
                    (HandType)roundData.OpponentHand,
                    (GameResult)roundData.Result
                );
            }

            if (data.FinalResult >= 0)
            {
                record.Complete((GameResult)data.FinalResult);
            }

            record.RestoreTimes(startTime, data.FinalResult >= 0 ? endTime : null);
            return true;
        }

        #endregion
    }

    #region Save Data Classes

    [Serializable]
    public class BattleHistorySaveData
    {
        public List<MatchRecordSaveData> Matches = new();
    }

    [Serializable]
    public class MatchRecordSaveData
    {
        public int Stage;
        public int FinalResult;
        public long StartTime;
        public long EndTime;
        public List<RoundRecordSaveData> Rounds = new();
    }

    [Serializable]
    public class RoundRecordSaveData
    {
        public int PlayerHand;
        public int OpponentHand;
        public int Result;
        public int RoundNumber;
    }

    #endregion
}
